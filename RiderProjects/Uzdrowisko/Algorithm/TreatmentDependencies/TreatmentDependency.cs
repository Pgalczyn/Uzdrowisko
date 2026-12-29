using System.Text.RegularExpressions;

namespace Algorithm.TreatmentDependencies;

public class TreatmentDependency
{
    private static readonly Regex SingleFlagRegex = new(@"^\d+_(G_-?\d+|S_\d+)$", RegexOptions.Compiled);
    public string DbFlag { get; }
    public DependencyType DependencyType { get; }
    public string TargetType { get; }
    public int TargetId { get; }

    public TreatmentDependency(string dbFlag)
    {
        DbFlag = dbFlag;

        (DependencyType, TargetType, TargetId) = ParseDependencyParameters(dbFlag);
    }

    public override string ToString()
    {
        return DbFlag;
    }
    
    private static void ValidateFlag(string? rawFlag)
    {
        if (string.IsNullOrWhiteSpace(rawFlag))
        {
            return;
        }

        if (!SingleFlagRegex.IsMatch(rawFlag))
        {
            throw new ArgumentException("Flag is invalid");
        }
    }

    public static (DependencyType dependencyType, string targetType, int targetId) ParseDependencyParameters(string dbFlag)
    {
        ValidateFlag(dbFlag);
        
        string[] parameters = dbFlag.Split('_');

        if (!int.TryParse(parameters[0], out int typeValue) ||
            !Enum.IsDefined(typeof(DependencyType), typeValue))
        {
            throw new ArgumentException("Invalid dependency type");
        }

        DependencyType dependencyType = (DependencyType)typeValue;

        string targetType = parameters[1];

        int targetId = int.Parse(parameters[2]);

        return (dependencyType, targetType, targetId);
    }
}