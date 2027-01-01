using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public class EveningEvaluator : PlanCostEvaluator {
	// Maximum number of blocks in a day (24h with 1-minute blocks). The metric is
	// shifted by this constant so that it increases (instead of decreases) when
	// treatments are added. It is still minimized by placing treatments late in
	// the day, just like the previous negative score.
	private const int BlockCeiling = 24 * 60;

	public int Evaluate(List<Appointment> appointments) {
		long value = 0;
		foreach (Appointment appointment in appointments) {
			value += Cost(appointment);
		}

		return value >= int.MaxValue ? int.MaxValue : (int)value;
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

	// Favour later blocks within a day.
	public int GetPlacementPriority(Appointment appointment)
		=> -appointment.BlockFrom;

	private static long Cost(Appointment appointment) {
		int length = appointment.BlockTo - appointment.BlockFrom;
		long position = (long)length * (appointment.BlockFrom + appointment.BlockTo - 1) / 2;
		return (long)length * BlockCeiling - position;
	}

	private sealed class State : PlanSearchState {
		private long _score;

		public override int LowerBound
			=> _score >= int.MaxValue ? int.MaxValue : (int)_score;

		public override void Add(Appointment appointment) => _score += Cost(appointment);

		public override void Remove(Appointment appointment) => _score -= Cost(appointment);
	}
}
