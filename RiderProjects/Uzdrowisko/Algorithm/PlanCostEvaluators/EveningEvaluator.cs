using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class EveningEvaluator : PlanCostEvaluator {
	public int Evaluate(Schedule cschedule, List<Appointment> newAppointments) {
		int value = 0;
		foreach (Appointment appointment in newAppointments) {
			int length = appointment.BlockTo - appointment.BlockFrom;
			value += 1000 - length*(appointment.BlockFrom + appointment.BlockTo - 1) / 2; // The 1000 is just to keep the value above 0... hopefully
		}

		return value;
	}
}