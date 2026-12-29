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
}