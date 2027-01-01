using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class MorningEvaluator : PlanCostEvaluator {
	public int Evaluate(List<Appointment> appointments) {
		int value = 0;
		foreach (Appointment appointment in appointments) {
			value += Cost(appointment);
		}

		return value;
	}

	public PlanSearchState CreateSearchState(
		IReadOnlyList<Appointment> fixedAppointments,
		int totalBlockLength,
		int blocksPerDay)
	{
		var state = new State();
		foreach (Appointment appointment in fixedAppointments)
			state.Add(appointment);
		return state;
	}

	public int GetPlacementPriority(Appointment appointment)
		=> appointment.BlockFrom;

	private static int Cost(Appointment appointment) {
		int length = appointment.BlockTo - appointment.BlockFrom;
		return length * (appointment.BlockFrom + appointment.BlockTo - 1) / 2;
	}

	private sealed class State : PlanSearchState {
		private int _score;

		public override int LowerBound => _score;

		public override void Add(Appointment appointment) => _score += Cost(appointment);

		public override void Remove(Appointment appointment) => _score -= Cost(appointment);
	}
}
