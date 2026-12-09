using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class MorningEvaluator : PlanCostEvaluator {
	public int Evaluate(Schedule cschedule, List<Appointment> newAppointments) {
		int value = 0;
		foreach (Appointment appointment in newAppointments) {
			int length = appointment.BlockTo - appointment.BlockFrom;
			value += length*(appointment.BlockFrom + appointment.BlockTo - 1) / 2;
		}

		return value;
	}
}