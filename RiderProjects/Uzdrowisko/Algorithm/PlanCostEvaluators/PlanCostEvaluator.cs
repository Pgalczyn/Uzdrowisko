using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public interface PlanCostEvaluator {
	public int Evaluate(Schedule cschedule, List<Appointment> newAppointments);
}