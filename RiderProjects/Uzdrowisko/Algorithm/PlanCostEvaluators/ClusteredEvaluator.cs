using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class ClusteredEvaluator: PlanCostEvaluator {
	private const int DayPenalty = 1_000_000;

	public int Evaluate(List<Appointment> newAppointments) {
		if (newAppointments.Count == 0)
			return 0;

		int usedDays = 0;
		int totalGaps = 0;

		foreach (var day in newAppointments.GroupBy(a => a.Date))
		{
			usedDays++;

			var sorted = day
				.OrderBy(a => a.BlockFrom)
				.ToList();

			for (int i = 1; i < sorted.Count; i++)
			{
				int gap = sorted[i].BlockFrom -
						  sorted[i - 1].BlockTo;

				totalGaps += Math.Max(0, gap);
			}
		}

		return usedDays * DayPenalty + totalGaps;
	}

	public PlanSearchState CreateSearchState(
		IReadOnlyList<Appointment> fixedAppointments,
		int totalBlockLength,
		int blocksPerDay)
	{
		var state = new State(totalBlockLength, blocksPerDay);
		foreach (Appointment appointment in fixedAppointments)
			state.Add(appointment);
		return state;
	}

	// Prefer reusing days that are already used.
	public bool HasDynamicDayOrdering => true;

	public int GetDayPriority(DateOnly date, PlanSearchState state)
		=> state.IsDayUsed(date) ? 0 : 1;

	private sealed class DayData
	{
		private readonly List<Appointment> _appointments = new();
		private int _minStart;
		private int _maxEnd;

		public int MinStart => _minStart;
		public int MaxEnd => _maxEnd;

		public bool IsEmpty => _appointments.Count == 0;

		public void Add(Appointment appointment)
		{
			if (_appointments.Count == 0)
			{
				_minStart = appointment.BlockFrom;
				_maxEnd = appointment.BlockTo;
			}
			else
			{
				if (appointment.BlockFrom < _minStart)
					_minStart = appointment.BlockFrom;
				if (appointment.BlockTo > _maxEnd)
					_maxEnd = appointment.BlockTo;
			}

			_appointments.Add(appointment);
		}

		public void Remove(Appointment appointment)
		{
			if (_appointments.Count > 0 &&
			    ReferenceEquals(_appointments[^1], appointment))
			{
				_appointments.RemoveAt(_appointments.Count - 1);
			}
			else
			{
				_appointments.Remove(appointment);
			}

			if (_appointments.Count == 0)
			{
				_minStart = 0;
				_maxEnd = 0;
				return;
			}

			if (appointment.BlockFrom == _minStart || appointment.BlockTo == _maxEnd)
			{
				_minStart = _appointments[0].BlockFrom;
				_maxEnd = _appointments[0].BlockTo;
				for (int i = 1; i < _appointments.Count; i++)
				{
					var current = _appointments[i];
					if (current.BlockFrom < _minStart)
						_minStart = current.BlockFrom;
					if (current.BlockTo > _maxEnd)
						_maxEnd = current.BlockTo;
				}
			}
		}
	}

	private sealed class State : PlanSearchState
	{
		private readonly int _totalBlockLength;
		private readonly int _minimumUsedDays;
		private readonly Dictionary<DateOnly, DayData> _days = new();
		private long _totalSpan;

		public State(int totalBlockLength, int blocksPerDay)
		{
			_totalBlockLength = totalBlockLength;
			_minimumUsedDays = totalBlockLength <= 0 || blocksPerDay <= 0
				? 0
				: (totalBlockLength + blocksPerDay - 1) / blocksPerDay;
		}

		public override int LowerBound
		{
			get
			{
				// All appointments of the customer are non-overlapping, so one day
				// can hold at most blocksPerDay blocks of appointments.
				int usedDays = Math.Max(_days.Count, _minimumUsedDays);
				if (usedDays == 0)
					return 0;

				// Future appointments can only fill existing gaps, not make them
				// disappear entirely. The total gap on the currently used days is
				// at least sum(span) - total duration of all appointments.
				long minimumGaps = _totalSpan - _totalBlockLength;
				if (minimumGaps < 0)
					minimumGaps = 0;
				if (minimumGaps > DayPenalty)
					minimumGaps = DayPenalty;

				long bound = (long)usedDays * DayPenalty + minimumGaps;
				return bound >= int.MaxValue ? int.MaxValue : (int)bound;
			}
		}

		public override void Add(Appointment appointment)
		{
			if (!_days.TryGetValue(appointment.Date, out DayData? day))
			{
				day = new DayData();
				_days[appointment.Date] = day;
			}

			long oldSpan = day.IsEmpty ? 0 : day.MaxEnd - day.MinStart;
			day.Add(appointment);
			long newSpan = day.MaxEnd - day.MinStart;
			_totalSpan += newSpan - oldSpan;
		}

		public override void Remove(Appointment appointment)
		{
			if (!_days.TryGetValue(appointment.Date, out DayData? day))
				return;

			long oldSpan = day.IsEmpty ? 0 : day.MaxEnd - day.MinStart;
			day.Remove(appointment);
			if (day.IsEmpty)
			{
				_days.Remove(appointment.Date);
				_totalSpan -= oldSpan;
			}
			else
			{
				long newSpan = day.MaxEnd - day.MinStart;
				_totalSpan += newSpan - oldSpan;
			}
		}

		public override bool IsDayUsed(DateOnly date) => _days.ContainsKey(date);
	}
}
