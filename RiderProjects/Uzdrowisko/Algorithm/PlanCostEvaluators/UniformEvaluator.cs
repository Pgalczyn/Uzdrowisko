using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class UniformEvaluator: PlanCostEvaluator {
	public int Evaluate(List<Appointment> appointments) {
		if (appointments.Count == 0)
			return 0;

		var dailyLoad = appointments
			.GroupBy(a => a.Date)
			.Select(g => g.Sum(a => a.BlockTo - a.BlockFrom))
			.ToList();

		double average = dailyLoad.Average();

		double score = dailyLoad.Sum(load =>
			Math.Pow(load - average, 2));

		return (int)Math.Min(int.MaxValue, Math.Round(score));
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

	public int GetPlacementPriority(Appointment appointment)
		=> appointment.BlockFrom;

	// Prefer days that currently have the smallest load.
	public bool HasDynamicDayOrdering => true;

	public int GetDayPriority(DateOnly date, PlanSearchState state)
		=> state.GetDayLoad(date);

	private sealed class State : PlanSearchState
	{
		private readonly int _totalBlockLength;
		private readonly int _minimumUsedDays;
		private readonly Dictionary<DateOnly, long> _loads = new();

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
				int usedDays = Math.Max(_loads.Count, _minimumUsedDays);
				if (usedDays == 0)
					return 0;

				double total = _totalBlockLength;
				double mean = total / usedDays;
				double heavySum = 0;
				int heavyCount = 0;
				double variance = 0;

				foreach (long load in _loads.Values)
				{
					if (load > mean)
					{
						heavySum += load;
						heavyCount++;
						double deviation = load - mean;
						variance += deviation * deviation;
					}
				}

				// No day is forced above the final average: the remaining load can
				// be distributed to make all used days equal, giving variance 0.
				if (heavyCount == 0)
					return 0;

				int otherDays = usedDays - heavyCount;
				if (otherDays > 0)
				{
					double otherMean = (total - heavySum) / otherDays;
					double deviation = otherMean - mean;
					variance += otherDays * deviation * deviation;
				}

				// Protect against floating point noise pushing a bound above the
				// value returned by Evaluate for a completion of this plan.
				variance -= 1e-9;
				if (variance < 0)
					variance = 0;

				return (int)Math.Min(int.MaxValue, Math.Round(variance));
			}
		}

		public override void Add(Appointment appointment)
		{
			long length = appointment.BlockTo - appointment.BlockFrom;
			_loads.TryGetValue(appointment.Date, out long current);
			_loads[appointment.Date] = current + length;
		}

		public override void Remove(Appointment appointment)
		{
			long length = appointment.BlockTo - appointment.BlockFrom;
			if (!_loads.TryGetValue(appointment.Date, out long current))
				return;

			current -= length;
			if (current <= 0)
				_loads.Remove(appointment.Date);
			else
				_loads[appointment.Date] = current;
		}

		public override int GetDayLoad(DateOnly date)
			=> _loads.TryGetValue(date, out long load)
				? (load >= int.MaxValue ? int.MaxValue : (int)load)
				: 0;

		public override bool IsDayUsed(DateOnly date) => _loads.ContainsKey(date);
	}
}
