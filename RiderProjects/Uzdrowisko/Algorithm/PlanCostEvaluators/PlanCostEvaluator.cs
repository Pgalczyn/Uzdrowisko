using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public interface PlanCostEvaluator {
	public int Evaluate(Schedule schedule, List<Appointment> newAppointments);
}