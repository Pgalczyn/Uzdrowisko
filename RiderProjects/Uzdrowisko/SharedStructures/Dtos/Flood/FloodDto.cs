namespace SharedStructures.Dtos.Flood;

public class FloodDto
{
    public DateOnly DateFromFlood { get; set; }
    public DateOnly DateToFlood { get; set; }
    
    public DateOnly DateFromAfterFlood { get; set; }
    public DateOnly DateToAfterFlood { get; set; }
}