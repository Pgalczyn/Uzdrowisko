using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class ClusteredEvaluator: PlanCostEvaluator {
	public int Evaluate(Schedule cschedule, List<Appointment> newAppointments) {
		if (newAppointments.Count == 0)
			return 0;

		const int dayPenalty = 1_000_000;

		int usedDays = 0;
		int totalGaps = 0;

		var grouped = newAppointments.GroupBy(a => a.Date);

		foreach (var day in grouped)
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

		return usedDays * dayPenalty + totalGaps;
	}
}