using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class ClusteredWithUniformDaysEvaluator: PlanCostEvaluator
{
    public int Evaluate(Schedule cschedule, List<Appointment> newAppointments) {
        if (newAppointments.Count == 0)
            return 0;
        
        var dailyLoad = newAppointments
            .GroupBy(a => a.Date)
            .Select(g => g.Sum(a => a.BlockTo - a.BlockFrom))
            .ToList();

        double average = dailyLoad.Average();

        double averageLoadScore = dailyLoad.Sum(load =>
            Math.Pow(load - average, 2));

        int totalGaps = 0;

        var grouped = newAppointments.GroupBy(a => a.Date);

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
}