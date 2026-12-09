using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class EveningEvaluator : PlanCostEvaluator {
	public int Evaluate(List<Appointment> appointments) {
		int value = 0;
		foreach (Appointment appointment in appointments) {
			int length = appointment.BlockTo - appointment.BlockFrom;
			value -= length*(appointment.BlockFrom + appointment.BlockTo - 1) / 2;
		}

		return value;
	}
}