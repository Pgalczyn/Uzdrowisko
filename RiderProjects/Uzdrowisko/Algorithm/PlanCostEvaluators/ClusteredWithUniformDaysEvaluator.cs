using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class ClusteredWithUniformDaysEvaluator: PlanCostEvaluator
{
    public int Evaluate(List<Appointment> appointments) {
        if (appointments.Count == 0)
            return 0;

        var dailyLoad = appointments
            .GroupBy(a => a.Date)
            .Select(g => g.Sum(a => a.BlockTo - a.BlockFrom))
            .ToList();

        double average = dailyLoad.Average();

        double averageLoadScore = dailyLoad.Sum(load =>
            Math.Pow(load - average, 2));

        int totalGaps = 0;

        var grouped = appointments.GroupBy(a => a.Date);

        foreach (var day in grouped)
        {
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

        return Math.Min(int.MaxValue, 100 * (int)Math.Round(averageLoadScore) + totalGaps);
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

    // Prefer reusing already used days, choosing the least loaded one first.
    public bool HasDynamicDayOrdering => true;

    public int GetDayPriority(DateOnly date, PlanSearchState state)
        => state.IsDayUsed(date) ? state.GetDayLoad(date) : int.MaxValue;

    private sealed class DayData
    {
        private readonly List<Appointment> _appointments = new();
        private int _minStart;
        private int _maxEnd;

        public int MinStart => _minStart;
        public int MaxEnd => _maxEnd;
        public long Load { get; private set; }

        public bool IsEmpty => _appointments.Count == 0;

        public void Add(Appointment appointment)
        {
            long length = appointment.BlockTo - appointment.BlockFrom;
            Load += length;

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

            long length = appointment.BlockTo - appointment.BlockFrom;
            Load -= length;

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
                int usedDays = Math.Max(_days.Count, _minimumUsedDays);
                if (usedDays == 0)
                    return 0;

                double total = _totalBlockLength;
                double mean = total / usedDays;
                double heavySum = 0;
                int heavyCount = 0;
                double variance = 0;

                foreach (DayData day in _days.Values)
                {
                    long load = day.Load;
                    if (load > mean)
                    {
                        heavySum += load;
                        heavyCount++;
                        double deviation = load - mean;
                        variance += deviation * deviation;
                    }
                }

                if (heavyCount > 0)
                {
                    int otherDays = usedDays - heavyCount;
                    if (otherDays > 0)
                    {
                        double otherMean = (total - heavySum) / otherDays;
                        double deviation = otherMean - mean;
                        variance += otherDays * deviation * deviation;
                    }
                }
                else
                {
                    variance = 0;
                }

                // Protect against floating point noise pushing a bound above the
                // value returned by Evaluate for a completion of this plan.
                variance -= 1e-9;
                if (variance < 0)
                    variance = 0;

                int roundedVariance =
                    (int)Math.Min(int.MaxValue, Math.Round(variance));

                long minimumGaps = _totalSpan - _totalBlockLength;
                if (minimumGaps < 0)
                    minimumGaps = 0;

                long bound = 100L * roundedVariance + minimumGaps;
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

        public override int GetDayLoad(DateOnly date)
            => _days.TryGetValue(date, out DayData? day)
                ? (day.Load >= int.MaxValue ? int.MaxValue : (int)day.Load)
                : 0;

        public override bool IsDayUsed(DateOnly date) => _days.ContainsKey(date);
    }
}
