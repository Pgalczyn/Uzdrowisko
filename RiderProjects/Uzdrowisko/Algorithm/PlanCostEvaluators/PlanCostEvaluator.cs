using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public interface PlanCostEvaluator {
	public int Evaluate(List<Appointment> appointments);

	/// <summary>
	/// Creates an incremental, stateful evaluator used by the backtracking search.
	/// The returned state must provide a valid lower bound of the final score of
	/// every plan extending the currently placed appointments.
	/// </summary>
	PlanSearchState CreateSearchState(
		IReadOnlyList<Appointment> fixedAppointments,
		int totalBlockLength,
		int blocksPerDay)
		=> new DefaultPlanSearchState(this, fixedAppointments);

	/// <summary>
	/// Lower values are tried first for appointments on the same day.
	/// </summary>
	int GetPlacementPriority(Appointment appointment)
		=> appointment.BlockFrom;

	/// <summary>
	/// Whether the order of days should be recalculated after each placement.
	/// </summary>
	bool HasDynamicDayOrdering => false;

	/// <summary>
	/// Lower values are tried first when <see cref="HasDynamicDayOrdering"/> is true.
	/// </summary>
	int GetDayPriority(DateOnly date, PlanSearchState state) => 0;
}
