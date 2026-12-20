using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SharedStructures.Dtos.Appointment;

namespace Uzdrowisko.API.PDF_Generation;

public sealed class PatientScheduleDocument(PatientSchedulePdfData data) : IDocument
{
    private static readonly CultureInfo PolishCulture = CultureInfo.GetCultureInfo("pl-PL");

    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public void Compose(IDocumentContainer container)
    {
        var allDates = new List<DateOnly>();
        for (var d = data.DateFrom; d <= data.DateTo; d = d.AddDays(1))
            allDates.Add(d);

        // Jeśli pobyt trwa np. 14 lub 21 dni, dzielimy go na strony po max 7 dni
        var weekChunks = allDates.Chunk(7).ToList();
        var appointmentsByDate = data.Appointments
            .GroupBy(a => a.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var blockLen = Math.Max(1, data.TimeBlockLengthMinutes);
        var totalMinutes = Math.Max(blockLen, data.EndWorkMinutes - data.StartWorkMinutes);
        var slotCount = (int)Math.Ceiling(totalMinutes / (double)blockLen);
        var slotHeight = Math.Clamp(440f / slotCount, 9f, 26f);

        foreach (var daysOnPage in weekChunks)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Darken3));

                page.Header().PaddingBottom(8).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text($"Plan zabiegów: {data.PatientFullName}").FontSize(14).Bold();
                        col.Item().Text(
                            $"Pobyt: {data.DateFrom:dd.MM.yyyy} – {data.DateTo:dd.MM.yyyy}  |  " +
                            $"Strona: {daysOnPage[0]:dd.MM.yyyy} – {daysOnPage[^1]:dd.MM.yyyy}")
                            .FontSize(9).FontColor(Colors.Grey.Darken1);
                    });

                    row.ConstantItem(220).AlignRight().AlignMiddle().Text(text =>
                    {
                        text.Span("Blok siatki: ").SemiBold();
                        text.Span($"{blockLen} min  |  ");
                        text.Span("Przerwa między zabiegami: ").SemiBold();
                        text.Span($"{data.BufferTimeMinutes} min");
                    });
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(42);
                        foreach (var _ in daysOnPage)
                            columns.RelativeColumn();
                    });

                    // Wiersz 1: nagłówki kolumn (Godzina + dni)
                    table.Cell().Row(1).Column(1)
                        .Background(Colors.Grey.Darken3)
                        .Padding(4)
                        .AlignCenter().AlignMiddle()
                        .Text("Godz.").FontColor(Colors.White).Bold();

                    for (var i = 0; i < daysOnPage.Length; i++)
                    {
                        var day = daysOnPage[i];
                        var dayName = day.ToString("ddd", PolishCulture);

                        table.Cell().Row(1).Column((uint)(i + 2))
                            .Background(Colors.Grey.Darken3)
                            .BorderLeft(0.5f).BorderColor(Colors.Grey.Darken1)
                            .Padding(3)
                            .AlignCenter()
                            .Text(t =>
                            {
                                t.Span($"{dayName.ToUpper(PolishCulture)} ").FontColor(Colors.White).Bold();
                                t.Span($"{day:dd.MM}").FontColor(Colors.Grey.Lighten3);
                            });
                    }

                    // Warstwa 1: pusta siatka godzinowa (wiersze 2 .. slotCount + 1)
                    for (var slot = 0; slot < slotCount; slot++)
                    {
                        var rowIdx = (uint)(slot + 2);
                        var slotStartMin = data.StartWorkMinutes + slot * blockLen;
                        var showLabel = slotHeight >= 16f || slotStartMin % 60 == 0;
                        var isFullHour = slotStartMin % 60 == 0;
                        var borderColor = isFullHour ? Colors.Grey.Medium : Colors.Grey.Lighten3;

                        table.Cell().Row(rowIdx).Column(1)
                            .Height(slotHeight)
                            .BorderTop(0.5f).BorderColor(borderColor)
                            .PaddingRight(4)
                            .AlignRight().AlignTop()
                            .Text(showLabel ? FormatMinutes(slotStartMin) : string.Empty)
                            .FontSize(6.5f)
                            .FontColor(Colors.Grey.Darken1);

                        for (var i = 0; i < daysOnPage.Length; i++)
                        {
                            var isWeekend = daysOnPage[i].DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                            table.Cell().Row(rowIdx).Column((uint)(i + 2))
                                .Height(slotHeight)
                                .Background(isWeekend ? Colors.Grey.Lighten5 : Colors.White)
                                .BorderTop(0.5f).BorderColor(borderColor)
                                .BorderLeft(0.5f).BorderColor(Colors.Grey.Lighten2);
                        }
                    }

                    // Warstwa 2: paski przerw technicznych (rysowane pod wizytami)
                    var bufferSlots = data.BufferTimeMinutes / blockLen;
                    if (bufferSlots > 0)
                    {
                        for (var i = 0; i < daysOnPage.Length; i++)
                        {
                            if (!appointmentsByDate.TryGetValue(daysOnPage[i], out var dayAppts))
                                continue;

                            foreach (var appt in dayAppts)
                            {
                                var (_, rowSpan, startSlot, valid) =
                                    CalculateSlotBounds(appt, data.StartWorkMinutes, data.EndWorkMinutes, blockLen, slotCount);
                                if (!valid) continue;

                                var bufStartSlot = startSlot + rowSpan;
                                if (bufStartSlot >= slotCount) continue;

                                var bufSpan = Math.Min(bufferSlots, slotCount - bufStartSlot);
                                table.Cell()
                                    .Row((uint)(bufStartSlot + 2))
                                    .Column((uint)(i + 2))
                                    .RowSpan((uint)bufSpan)
                                    .Padding(1)
                                    .Background(Colors.Amber.Lighten4)
                                    .AlignCenter().AlignMiddle()
                                    .Text($"przerwa {data.BufferTimeMinutes}'")
                                    .FontSize(5.5f)
                                    .FontColor(Colors.Amber.Darken3);
                            }
                        }
                    }

                    // Warstwa 3: kafelki zabiegów (na wierzchu siatki i przerw)
                    for (var i = 0; i < daysOnPage.Length; i++)
                    {
                        if (!appointmentsByDate.TryGetValue(daysOnPage[i], out var dayAppts))
                            continue;

                        foreach (var appt in dayAppts)
                        {
                            var (rowIdx, rowSpan, _, valid) =
                                CalculateSlotBounds(appt, data.StartWorkMinutes, data.EndWorkMinutes, blockLen, slotCount);
                            if (!valid) continue;

                            var roomLabel = string.IsNullOrWhiteSpace(appt.RoomNumber)
                                ? appt.RoomName
                                : $"Sala {appt.RoomNumber}";

                            var details = string.Join(" • ",
                                new[] { roomLabel, appt.EmployeeFullName }
                                    .Where(s => !string.IsNullOrWhiteSpace(s)));

                            table.Cell()
                                .Row(rowIdx)
                                .Column((uint)(i + 2))
                                .RowSpan((uint)rowSpan)
                                .Padding(1)
                                .Background(Colors.Teal.Lighten4)
                                .BorderLeft(2f).BorderColor(Colors.Teal.Darken2)
                                .PaddingHorizontal(3).PaddingVertical(1)
                                .Column(col =>
                                {
                                    col.Item().Text(t =>
                                    {
                                        t.DefaultTextStyle(x => x.FontSize(6.0f).FontColor(Colors.Teal.Darken4));
                                        t.ClampLines(1);
                                        t.Span($"{appt.TimeFrom:HH:mm}–{appt.TimeTo:HH:mm} ").Bold();
                                        t.Span(appt.TreatmentName).SemiBold();
                                    });

                                    if (rowSpan >= 3)
                                    {
                                        if (!string.IsNullOrWhiteSpace(roomLabel))
                                        {
                                            col.Item().Text(roomLabel)
                                                .FontSize(5.2f).FontColor(Colors.Grey.Darken2);
                                        }

                                        if (!string.IsNullOrWhiteSpace(appt.EmployeeFullName))
                                        {
                                            col.Item().Text(appt.EmployeeFullName)
                                                .FontSize(5.2f).FontColor(Colors.Grey.Darken2);
                                        }
                                    }
                                    else if (!string.IsNullOrWhiteSpace(details))
                                    {
                                        col.Item().Text(details)
                                            .FontSize(5.0f).FontColor(Colors.Grey.Darken2);
                                    }
                                });
                        }
                    }
                });

                page.Footer().PaddingTop(6).Row(row =>
                {
                    row.RelativeItem()
                        .Text($"Wygenerowano: {DateTime.Now:dd.MM.yyyy HH:mm}")
                        .FontSize(6.5f).FontColor(Colors.Grey.Darken1);

                    row.ConstantItem(80).AlignRight().Text(x =>
                    {
                        x.DefaultTextStyle(s => s.FontSize(6.2f).FontColor(Colors.Teal.Darken4));
                        x.Span("Strona ");
                        x.CurrentPageNumber();
                        x.Span(" / ");
                        x.TotalPages();
                    });
                });
            });
        }
    }

    private static (uint RowIdx, int RowSpan, int StartSlot, bool Valid) CalculateSlotBounds(
        AppointmentResponseDto appt, int startWorkMin, int endWorkMin, int blockLen, int slotCount)
    {
        var apptStart = ToMinutes(appt.TimeFrom);
        var apptEnd = ToMinutes(appt.TimeTo);

        if (apptEnd <= startWorkMin || apptStart >= endWorkMin)
            return (0, 0, 0, false);

        var clampedStart = Math.Max(apptStart, startWorkMin);
        var clampedEnd = Math.Min(apptEnd, endWorkMin);

        var startSlot = (clampedStart - startWorkMin) / blockLen;
        var endSlotExclusive = (int)Math.Ceiling((clampedEnd - startWorkMin) / (double)blockLen);
        var rowSpan = Math.Max(1, Math.Min(slotCount - startSlot, endSlotExclusive - startSlot));

        return ((uint)(startSlot + 2), rowSpan, startSlot, true);
    }

    // Jeśli TimeFrom/TimeTo są typu TimeSpan zamiast TimeOnly, zmień na: (int)time.TotalMinutes
    private static int ToMinutes(TimeOnly time) => time.Hour * 60 + time.Minute;

    private static string FormatMinutes(int totalMinutes) =>
        $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
}
