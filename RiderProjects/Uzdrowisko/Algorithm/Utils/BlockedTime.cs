namespace Algorithm.Utils;

public class BlockedTime {
	public DateOnly Date { get; set; }
	public int Start { get; set; }
	public int End { get; set; }

	public BlockedTime(DateOnly date, int start, int end) {
		Date = date;
		Start = start;
		End = end;
	}
}