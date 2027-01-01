using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Algorithm.PlanCostEvaluators;

public abstract class PlanSearchState
{
	/// <summary>
	/// A lower bound of the score of any complete plan obtained by adding more
	/// appointments to the current partial plan. Must never decrease when
	/// appointments are added.
	/// </summary>
	public abstract int LowerBound { get; }

	public abstract void Add(Appointment appointment);
	public abstract void Remove(Appointment appointment);

	/// <summary>
	/// Load of a day in time blocks, used by evaluators that order days dynamically.
	/// </summary>
	public virtual int GetDayLoad(DateOnly date) => 0;

	public virtual bool IsDayUsed(DateOnly date) => false;
}

/// <summary>
/// Fallback state for evaluators that do not provide an incremental implementation.
/// It keeps the old behavior of evaluating the whole partial plan.
/// </summary>
public sealed class DefaultPlanSearchState : PlanSearchState
{
	private readonly PlanCostEvaluator _evaluator;
	private readonly List<Appointment> _appointments;

	public DefaultPlanSearchState(
		PlanCostEvaluator evaluator,
		IReadOnlyList<Appointment> fixedAppointments)
	{
		_evaluator = evaluator;
		_appointments = new List<Appointment>(fixedAppointments.Count + 8);
		_appointments.AddRange(fixedAppointments);
	}

	public override int LowerBound => _evaluator.Evaluate(_appointments);

	public override void Add(Appointment appointment) => _appointments.Add(appointment);

	public override void Remove(Appointment appointment)
	{
		if (_appointments.Count > 0 &&
		    ReferenceEquals(_appointments[^1], appointment))
		{
			_appointments.RemoveAt(_appointments.Count - 1);
		}
		else
		{
			_appointments.Remove(appointment);
		}
	}
}
