using SharedStructures.Enums;

namespace SharedStructures.Dtos.Schedule;

public class CostFunctionDto
{
   public CostEvaluator Evaluator { get; set; } = CostEvaluator.Uniform;
}