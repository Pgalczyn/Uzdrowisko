namespace Algorithm.TreatmentDependencies;

using System.Linq;
public class ComplexTreatmentDependency
{
    public string? DbFlag { get; }
    public List<string> SingularDependenciesFlags { get; }

    public ComplexTreatmentDependency(string dbFlag)
    {
        DbFlag = dbFlag;
        SingularDependenciesFlags = string.IsNullOrWhiteSpace(DbFlag)
            ? new List<string>()
            : dbFlag
                .Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
    }

    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(DbFlag) ? "" : DbFlag;
    }
}