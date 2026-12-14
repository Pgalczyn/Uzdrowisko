using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public interface PlanCostEvaluator {
	public int Evaluate(List<Appointment> appointments);
}