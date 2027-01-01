using Algorithm.TreatmentDependencies;
using Algorithm.Utils;

namespace Algorithm;

using System;
using System.Collections.Generic;
using System.Linq;

using Uzdrowisko.Infrastructure.DataBase.Entities;
using PlanCostEvaluators;

public class Scheduler {
    // Configuration
    public readonly int BufferTime;
    public readonly int TimeBlockLength;
    public readonly int StartWorkHour;
    public readonly int EndWorkHour;

    public readonly int BlocksPerDay;
    
    public String failureReason = "No failure"; // debugging only - remove it once everything works!

    // TEMPORARY - change this after adding categories and custom groups to database
    public static readonly TreatmentGroups TreatmentGroups = new();

    public int GetBlock(TimeOnly time) {
        int minutes = (int) time.ToTimeSpan().TotalMinutes;
        minutes -= StartWorkHour;
		
        return (minutes+TimeBlockLength-1)/TimeBlockLength; // It's the same as Top(minutes/timeBlockLength)
    }

    public TimeOnly GetTime(int block) {
        return TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(block * TimeBlockLength + StartWorkHour));
    }

    public Scheduler(
        int bufferTimeMinutes, // 1440 = 24*60 => 24h => different days
        int timeBlockLengthMinutes, // 30 => 30 minutes
        int startWorkHourMinutesOfDay, // 480 = 8*60 => 8 am
        int endWorkMinutesOfDay) // 960 = 16*60 => 4pm (16)
    {
        if (bufferTimeMinutes < 0)
            throw new ArgumentOutOfRangeException(nameof(bufferTimeMinutes));

        if (timeBlockLengthMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(timeBlockLengthMinutes));

        if (endWorkMinutesOfDay <= startWorkHourMinutesOfDay)
            throw new ArgumentException("End hour must be greater than start hour.");

        BlocksPerDay = (endWorkMinutesOfDay - startWorkHourMinutesOfDay) / timeBlockLengthMinutes;

        BufferTime = bufferTimeMinutes;
        TimeBlockLength = timeBlockLengthMinutes;
        StartWorkHour = startWorkHourMinutesOfDay;
        EndWorkHour = endWorkMinutesOfDay;
    }
    
    // ------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------

    private bool Overlaps(int aStart, int aEnd, int bStart, int bEnd) {
        return aStart < bEnd && bStart < aEnd;
    }

    private bool IsBlocked(
        DateOnly day,
        int start,
        int end,
        List<BlockedTime> blocksTaken)
    {
        foreach (var block in blocksTaken)
        {
            if (day==block.Date &&
                Overlaps(start, end, block.Start, block.End))
                return true;
        }

        return false;
    }

    // ------------------------------------------------------------
    // Customer identification
    // ------------------------------------------------------------

    private bool BelongsToCustomer(
        Appointment appointment,
        int patientId) {
        return appointment.Schedule.Stay.PatientId == patientId;
    }

    // ------------------------------------------------------------
    // Resource compatibility
    // ------------------------------------------------------------

    private List<Room> CompatibleRooms(
        Treatment treatment,
        List<Room> rooms) {
        return rooms
            .Where(r => r.TreatmentId == treatment.Id && (r.Capacity == null || r.Capacity > 0))
            .ToList();
    }

    private List<Employee> CompatiblePersonnel(
        Treatment treatment,
        List<Employee> personel)
    {

        return personel
            .Where(p => p.RolesCollection.Any(r => r.Id == treatment.RequiredRole.Id))
            .ToList();
    }

    // ------------------------------------------------------------
    // Treatment constraints
    // ------------------------------------------------------------

    public static class TreatmentDependencyUtils {
        // TEMPORARY - update this method after adding categories and custom groups to database
        public static bool TreatmentsConflict(
            Treatment a,
            Treatment b,
            DependencyGraph dependencyGraph,
            TreatmentGroups treatmentGroups)
        {
            if (!dependencyGraph.Graph.ContainsKey(a) &&
                !dependencyGraph.Graph.ContainsKey(b))
            {
                return false;
            }

            if (dependencyGraph.Graph.ContainsKey(a)) {
                foreach (TreatmentDependency dep in dependencyGraph.Graph[a]) {
                    if (dep.DependencyType == DependencyType.Conflict ||
                        dep.DependencyType == DependencyType.Succession)
                    {
                        if (dep.TargetType == "S") {
                            if (dep.TargetId == b.Id) {
                                return true;
                            }
                        } else {
                            if (dep.TargetId == 0) {
                                return true;
                            }

                            if (dep.TargetId > 0) {
                                if (treatmentGroups.CategoryBasedGroups[dep.TargetId] == b.Type) {
                                    return true;
                                }
                            } else {
                                foreach (Treatment treatment in treatmentGroups.CustomGroups[dep.TargetId].Treatments) {
                                    if (treatment == b) {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (dependencyGraph.Graph.ContainsKey(b)) {
                foreach (TreatmentDependency dep in dependencyGraph.Graph[b]) {
                    if (dep.DependencyType == DependencyType.Conflict ||
                        dep.DependencyType == DependencyType.Precedence)
                    {
                        if (dep.TargetType == "S") {
                            if (dep.TargetId == a.Id) {
                                return true;
                            }
                        } else {
                            if (dep.TargetId == 0) {
                                return true;
                            }

                            if (dep.TargetId > 0) {
                                if (treatmentGroups.CategoryBasedGroups[dep.TargetId] == a.Type) {
                                    return true;
                                }
                            }
                            else {
                                foreach (Treatment treatment in treatmentGroups.CustomGroups[dep.TargetId].Treatments) {
                                    if (treatment == a) {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }
    }

    private bool RespectsTreatmentConstraints(
        Treatment treatment,
        DateOnly day,
        int start,
        int end,
        List<Appointment> placed,
        DependencyGraph dependencyGraph)
    {
        foreach (var other in placed) {
            if (day != other.Date)
                continue;

            if (!TreatmentDependencyUtils.TreatmentsConflict(
                    treatment,
                    other.Treatment,
                    dependencyGraph,
                    TreatmentGroups))
                continue;

            int gap;

            if (start >= other.BlockTo)
                gap = start - other.BlockTo;
            else if (other.BlockFrom >= end)
                gap = other.BlockFrom - end;
            else
                gap = 0;

            if (gap < BufferTime)
                return false;
        }

        return true;
    }

    // ------------------------------------------------------------
    // Room capacity
    // ------------------------------------------------------------

    private bool RoomHasCapacity(
        Room room,
        DateOnly day,
        int start,
        int end,
        List<Appointment> appointments,
        List<Appointment> placed)
    {
        for (int block = start; block < end; block++) {
            int usage = 0;

            foreach (var a in appointments) {
                if (a.Date != day)
                    continue;

                if (a.RoomId != room.Id)
                    continue;

                if (a.BlockFrom <= block && block < a.BlockTo)
                    usage++;
            }

            foreach (var p in placed) {
                if (p.Date != day)
                    continue;

                if (p.RoomId != room.Id)
                    continue;
    
                if (p.BlockFrom <= block && block < p.BlockTo)
                    usage++;
            }
            if (room.Capacity!=null && usage >= room.Capacity)
                return false;
        }

        return true;
    }

    // ------------------------------------------------------------
    // Employee availability
    // ------------------------------------------------------------

    private bool EmployeeIsAvailable(
        Employee employee,
        Room room,
        DateOnly day,
        int start,
        int end,
        List<Appointment> appointments,
        List<Appointment> placed)
    {
        foreach (var a in appointments) {
            if (a.Date != day)
                continue;

            if (a.EmployeeId != employee.Id)
                continue;

            if (!Overlaps(start, end, a.BlockFrom, a.BlockTo))
                continue;

            // Same employee can serve multiple customers
            // simultaneously in the same room.
            if (a.RoomId != room.Id)
                return false;
        }

        foreach (var p in placed) {
            if (p.Date != day)
                continue;

            if (p.EmployeeId != employee.Id)
                continue;

            if (!Overlaps(start, end, p.BlockFrom, p.BlockTo))
                continue;

            if (p.RoomId != room.Id)
                return false;
        }

        return true;
    }

    // ------------------------------------------------------------
    // Customer availability
    // ------------------------------------------------------------

    private bool CustomerIsAvailable(
        DateOnly day,
        int start,
        int end,
        List<Appointment> customerAppointments,
        List<Appointment> placed)
    {
        foreach (var a in customerAppointments) {
            if (a.Date != day)
                continue;

            if (Overlaps(start, end, a.BlockFrom, a.BlockTo))
                return false;
        }

        foreach (var p in placed) {
            if (p.Date != day)
                continue;

            if (Overlaps(start, end, p.BlockFrom, p.BlockTo))
                return false;
        }

        return true;
    }

    private sealed class PlacementOption {
        public Appointment Appointment { get; init; } = null!;
        public int TreatmentIndex { get; init; }
        public int Priority { get; init; }
        public int[]? RoomUsage { get; init; }
    }

    private sealed class PlacementDayGroup {
        public DateOnly Date { get; init; }
        public List<PlacementOption> Options { get; init; } = null!;
    }

    private static int CompareFlatPlacementOptions(PlacementOption a, PlacementOption b) {
        int comparison = a.Priority.CompareTo(b.Priority);
        if (comparison != 0)
            return comparison;

        comparison = a.Appointment.Date.CompareTo(b.Appointment.Date);
        if (comparison != 0)
            return comparison;

        return ComparePlacementOptions(a, b);
    }

    private static int ComparePlacementOptions(PlacementOption a, PlacementOption b) {
        int comparison = a.Priority.CompareTo(b.Priority);
        if (comparison != 0)
            return comparison;

        Appointment first = a.Appointment;
        Appointment second = b.Appointment;

        comparison = first.BlockFrom.CompareTo(second.BlockFrom);
        if (comparison != 0)
            return comparison;

        comparison = first.BlockTo.CompareTo(second.BlockTo);
        if (comparison != 0)
            return comparison;

        comparison = (first.RoomId ?? 0).CompareTo(second.RoomId ?? 0);
        if (comparison != 0)
            return comparison;

        comparison = (first.EmployeeId ?? 0).CompareTo(second.EmployeeId ?? 0);
        return comparison;
    }

    // ------------------------------------------------------------
    // Main scheduling method
    // ------------------------------------------------------------

    public void GenSchedule(
        /*  Returns list of Appointment objects, which represent scheduled
            appointments for a patient.
        */
        // List<Schedule> schedules, // list of already existing schedules, unused
        List<Appointment> appointments, // list of already existing appointments
        List<Room> rooms, // available rooms
        List<Employee> personnel, // available employees
        List<Treatment> treatments, // treatments we have to schedule for a patient
        Schedule cSchedule, // database entity object assigned for a patient
        List<BlockedTime> blocksTaken, // list of impossibilities (time slots when the patient is unavailable)
        PlanCostEvaluator? evaluator) // interface providing the function responsible for evaluating how good a plan is
    {
        //blocksTaken ??= new List<BlockedTime>();
        //DependencyGraph dependencyGraph = new DependencyGraph(treatments); // I'm moving it to a different place so it includes pre-existing appointments as well
        
        // --------------------------------------------------------
        // 1. Find dates
        // --------------------------------------------------------

        List<DateOnly> days = new List<DateOnly>();

        for (DateOnly day = cSchedule.Stay.DateFrom; day <= cSchedule.Stay.DateTo; day = day.AddDays(1)) {
            days.Add(day);
        }

        if (days.Count == 0) {
            failureReason = "No available days!";
            return;
        }

        // --------------------------------------------------------
        // 2. Existing appointments of this customer
        // --------------------------------------------------------

        List<Appointment> customerAppointments = appointments
            .Where(a => BelongsToCustomer(a, cSchedule.Stay.PatientId))
            .ToList();

        List<Treatment> allCustomerTreatments = treatments.Union(customerAppointments.Select(b => b.Treatment)).ToList();
        
        // TEMPORARY - remove this after adding support for custom groups in database
        var electrotherapyTreatmentsNames = new[]
        {
            "Jonoforeza",
            "Prądy diadynamiczne",
            "Prądy galwaniczne",
            "Prądy interferencyjne",
            "Prądy Kotza",
            "Prądy TENS",
            "Prądy Traberta"
        };
        foreach (var treatment in allCustomerTreatments)
        {
            if(electrotherapyTreatmentsNames.Contains(treatment.Name))
                TreatmentGroups.AddTreatmentToCustomGroup(treatment, -1);
        }
        // END OF TEMPORARY PART
        
        DependencyGraph dependencyGraph = new DependencyGraph(allCustomerTreatments); // moved to here!
        
        // --------------------------------------------------------
        // 3. Cache treatment conflicts and index fixed appointments
        // --------------------------------------------------------

        var relevantTreatments = new List<Treatment>();
        var treatmentIndex = new Dictionary<Treatment, int>();

        void RegisterTreatment(Treatment treatment) {
            if (!treatmentIndex.ContainsKey(treatment)) {
                treatmentIndex[treatment] = relevantTreatments.Count;
                relevantTreatments.Add(treatment);
            }
        }

        foreach (var treatment in treatments)
            RegisterTreatment(treatment);
        foreach (var appointment in customerAppointments)
            RegisterTreatment(appointment.Treatment);

        int relevantCount = relevantTreatments.Count;
        bool[,] conflicts = new bool[relevantCount, relevantCount];
        for (int i = 0; i < relevantCount; i++) {
            for (int j = 0; j < relevantCount; j++) {
                conflicts[i, j] = TreatmentDependencyUtils.TreatmentsConflict(
                    relevantTreatments[i],
                    relevantTreatments[j],
                    dependencyGraph,
                    TreatmentGroups);
            }
        }

        var dayIndex = new Dictionary<DateOnly, int>();
        for (int i = 0; i < days.Count; i++)
            dayIndex[days[i]] = i;

        // Blocks unavailable because of blocked times.
        var blockedBlocks = new bool[days.Count][];
        foreach (var block in blocksTaken) {
            if (!dayIndex.TryGetValue(block.Date, out int dayIdx))
                continue;

            var occupancy = blockedBlocks[dayIdx];
            if (occupancy == null) {
                occupancy = new bool[BlocksPerDay];
                blockedBlocks[dayIdx] = occupancy;
            }

            int from = Math.Max(0, block.Start);
            int to = Math.Min(BlocksPerDay, block.End);
            for (int b = from; b < to; b++)
                occupancy[b] = true;
        }

        // Existing appointments of this customer (used for availability and constraints).
        var customerOccupied = new bool[days.Count][];
        var customerByDay = new List<Appointment>?[days.Count];
        foreach (var appointment in customerAppointments) {
            if (!dayIndex.TryGetValue(appointment.Date, out int dayIdx))
                continue;

            var occupancy = customerOccupied[dayIdx];
            if (occupancy == null) {
                occupancy = new bool[BlocksPerDay];
                customerOccupied[dayIdx] = occupancy;
            }

            int from = Math.Max(0, appointment.BlockFrom);
            int to = Math.Min(BlocksPerDay, appointment.BlockTo);
            for (int b = from; b < to; b++)
                occupancy[b] = true;

            (customerByDay[dayIdx] ??= new List<Appointment>()).Add(appointment);
        }

        // Existing room usage (mutated while searching for capacity checks).
        var roomUsage = new Dictionary<(DateOnly, int), int[]>();
        // Existing employee appointments, indexed by day and employee.
        var existingEmployeeDay = new Dictionary<(DateOnly, int), List<Appointment>>();

        foreach (var appointment in appointments) {
            if (!dayIndex.ContainsKey(appointment.Date))
                continue;

            if (appointment.RoomId is int roomId) {
                var key = (appointment.Date, roomId);
                if (!roomUsage.TryGetValue(key, out var usage)) {
                    usage = new int[BlocksPerDay];
                    roomUsage[key] = usage;
                }

                int from = Math.Max(0, appointment.BlockFrom);
                int to = Math.Min(BlocksPerDay, appointment.BlockTo);
                for (int b = from; b < to; b++)
                    usage[b]++;
            }

            if (appointment.EmployeeId is int employeeId) {
                var key = (appointment.Date, employeeId);
                if (!existingEmployeeDay.TryGetValue(key, out var list)) {
                    list = new List<Appointment>();
                    existingEmployeeDay[key] = list;
                }

                list.Add(appointment);
            }
        }

        // --------------------------------------------------------
        // 4. Generate all possible placements (pre-filtered by fixed data)
        // --------------------------------------------------------

        var options = new Dictionary<Treatment, List<PlacementDayGroup>>();
        var flatOptions = new Dictionary<Treatment, List<PlacementOption>>();
        var optionCounts = new Dictionary<Treatment, int>();
        bool dynamicDayOrdering = evaluator?.HasDynamicDayOrdering ?? false;

        foreach (var treatment in treatments) {
            int length = (treatment.DurationMinutes + TimeBlockLength - 1) / TimeBlockLength;
            if (length <= 0 ||
                length > BlocksPerDay) {
                failureReason = "Can't allocate enough time for user (" + length.ToString() + " blocks)!";
                return;
            }

            // Repeated treatments share the same placement options.
            if (options.ContainsKey(treatment))
                continue;

            List<Room> availableRooms = CompatibleRooms(treatment, rooms);
            List<Employee> availablePersonnel = CompatiblePersonnel(treatment, personnel);

            if (availableRooms.Count == 0 ||
                availablePersonnel.Count == 0) {
                failureReason = "No available personel!";
                return;
            }

            int tIdx = treatmentIndex[treatment];
            var groups = new List<PlacementDayGroup>();
            var flat = new List<PlacementOption>();
            int totalOptions = 0;

            for (int dayIdx = 0; dayIdx < days.Count; dayIdx++) {
                DateOnly day = days[dayIdx];
                PlacementDayGroup? group = null;
                bool[]? blockedDay = blockedBlocks[dayIdx];
                bool[]? customerDay = customerOccupied[dayIdx];
                List<Appointment>? existingCustomerDay = customerByDay[dayIdx];

                for (int start = 0; start <= BlocksPerDay - length; start++) {
                    int end = start + length;
                    bool unavailable = false;

                    if (blockedDay != null) {
                        for (int b = start; b < end; b++) {
                            if (blockedDay[b]) {
                                unavailable = true;
                                break;
                            }
                        }
                    }
                    if (unavailable)
                        continue;

                    if (customerDay != null) {
                        for (int b = start; b < end; b++) {
                            if (customerDay[b]) {
                                unavailable = true;
                                break;
                            }
                        }
                    }
                    if (unavailable)
                        continue;

                    if (existingCustomerDay != null) {
                        foreach (var other in existingCustomerDay) {
                            if (!conflicts[tIdx, treatmentIndex[other.Treatment]])
                                continue;

                            int gap = start >= other.BlockTo
                                ? start - other.BlockTo
                                : (other.BlockFrom >= end
                                    ? other.BlockFrom - end
                                    : 0);

                            if (gap < BufferTime) {
                                unavailable = true;
                                break;
                            }
                        }
                    }
                    if (unavailable)
                        continue;

                    foreach (var room in availableRooms) {
                        var roomKey = (day, room.Id);
                        roomUsage.TryGetValue(roomKey, out var usage);

                        if (room.Capacity != null) {
                            int capacity = room.Capacity.Value;
                            bool roomOk = true;
                            if (usage != null) {
                                for (int b = start; b < end; b++) {
                                    if (usage[b] >= capacity) {
                                        roomOk = false;
                                        break;
                                    }
                                }
                            }

                            if (!roomOk)
                                continue;
                        }

                        foreach (var employee in availablePersonnel) {
                            if (existingEmployeeDay.TryGetValue((day, employee.Id), out var employeeAppointments)) {
                                bool employeeOk = true;
                                foreach (var other in employeeAppointments) {
                                    if (Overlaps(start, end, other.BlockFrom, other.BlockTo) &&
                                        other.RoomId != room.Id) {
                                        employeeOk = false;
                                        break;
                                    }
                                }

                                if (!employeeOk)
                                    continue;
                            }

                            if (room.Capacity != null && usage == null) {
                                usage = new int[BlocksPerDay];
                                roomUsage[roomKey] = usage;
                            }

                            var appointment = new Appointment() {
                                Treatment = treatment,
                                TreatmentId = treatment.Id,
                                Date = day,
                                BlockFrom = start,
                                BlockTo = end,
                                TimeFrom = GetTime(start),
                                TimeTo = GetTime(end),
                                RoomId = room.Id,
                                Room = room,
                                Employee = employee,
                                EmployeeId = employee.Id,
                                Status = "Temprorary"
                            };

                            var option = new PlacementOption {
                                Appointment = appointment,
                                TreatmentIndex = tIdx,
                                Priority = evaluator?.GetPlacementPriority(appointment) ?? appointment.BlockFrom,
                                RoomUsage = room.Capacity != null ? usage : null
                            };

                            if (dynamicDayOrdering) {
                                if (group == null) {
                                    group = new PlacementDayGroup {
                                        Date = day,
                                        Options = new List<PlacementOption>()
                                    };
                                }

                                group.Options.Add(option);
                            } else {
                                flat.Add(option);
                            }

                            totalOptions++;
                        }
                    }
                }

                if (dynamicDayOrdering && group != null) {
                    group.Options.Sort(ComparePlacementOptions);
                    groups.Add(group);
                }
            }

            if (dynamicDayOrdering) {
                options[treatment] = groups;
            } else {
                flat.Sort(CompareFlatPlacementOptions);
                flatOptions[treatment] = flat;
            }

            optionCounts[treatment] = totalOptions;

            if (totalOptions == 0) {
                failureReason = "No possible placement combinations!";
                return;
            }
        }

        // --------------------------------------------------------
        // 5. Order treatments by number of possible placements
        // --------------------------------------------------------

        List<Treatment> orderedTreatments = treatments
            .OrderBy(t => optionCounts[t])
            .ToList();

        // --------------------------------------------------------
        // 6. Backtracking search
        // --------------------------------------------------------

        List<Appointment> placed = new();
        List<int> placedTreatmentIndices = new();
        List<Appointment> currentPlan = new(customerAppointments);

        List<Appointment>? bestPlacements = null;
        long bestScore = long.MaxValue;
        int validPlansFound = 0;
        const int maxPlansToEvaluate = 2000; // time limit for planning
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        int totalBlockLength = 0;
        foreach (var appointment in customerAppointments)
            totalBlockLength += appointment.BlockTo - appointment.BlockFrom;
        foreach (var treatment in treatments)
            totalBlockLength += (treatment.DurationMinutes + TimeBlockLength - 1) / TimeBlockLength;

        PlanSearchState? state = evaluator?.CreateSearchState(customerAppointments, totalBlockLength, BlocksPerDay);
        var dayOrderBuffers = dynamicDayOrdering
            ? new PlacementDayGroup[orderedTreatments.Count][]
            : Array.Empty<PlacementDayGroup[]>();
        var dayPriorityBuffers = dynamicDayOrdering
            ? new int[orderedTreatments.Count][]
            : Array.Empty<int[]>();

        if (dynamicDayOrdering) {
            for (int i = 0; i < orderedTreatments.Count; i++) {
                int count = options[orderedTreatments[i]].Count;
                dayOrderBuffers[i] = new PlacementDayGroup[count];
                dayPriorityBuffers[i] = new int[count];
            }
        }

        bool IsCompatibleWithPlaced(Appointment appointment, int treatmentIdx) {
            int start = appointment.BlockFrom;
            int end = appointment.BlockTo;
            int count = placed.Count;

            for (int i = 0; i < count; i++) {
                var other = placed[i];
                if (other.Date != appointment.Date)
                    continue;

                // Customer availability: the customer cannot be in two places at once.
                if (start < other.BlockTo && other.BlockFrom < end)
                    return false;

                if (!conflicts[treatmentIdx, placedTreatmentIndices[i]])
                    continue;

                int gap;
                if (start >= other.BlockTo)
                    gap = start - other.BlockTo;
                else if (other.BlockFrom >= end)
                    gap = other.BlockFrom - end;
                else
                    gap = 0;

                if (gap < BufferTime)
                    return false;
            }

            return true;
        }

        long iterations = 0;

        bool TryPlaceOption(PlacementOption option, int index, int treatmentIdx) {
            if ((++iterations & 1023) == 0 &&
                (validPlansFound >= maxPlansToEvaluate || stopwatch.ElapsedMilliseconds > 2000))
                return false;

            if (evaluator == null && bestScore <= 0)
                return false;

            Appointment appointment = option.Appointment;

            if (!IsCompatibleWithPlaced(appointment, treatmentIdx))
                return true;

            if (option.RoomUsage != null) {
                int capacity = appointment.Room!.Capacity!.Value;
                bool hasCapacity = true;
                for (int b = appointment.BlockFrom; b < appointment.BlockTo; b++) {
                    if (option.RoomUsage[b] >= capacity) {
                        hasCapacity = false;
                        break;
                    }
                }
                if (!hasCapacity)
                    return true;
            }

            placed.Add(appointment);
            placedTreatmentIndices.Add(treatmentIdx);
            currentPlan.Add(appointment);
            state?.Add(appointment);

            if (option.RoomUsage != null) {
                for (int b = appointment.BlockFrom; b < appointment.BlockTo; b++)
                    option.RoomUsage[b]++;
            }

            Search(index + 1);

            if (option.RoomUsage != null) {
                for (int b = appointment.BlockFrom; b < appointment.BlockTo; b++)
                    option.RoomUsage[b]--;
            }

            state?.Remove(appointment);
            currentPlan.RemoveAt(currentPlan.Count - 1);
            placedTreatmentIndices.RemoveAt(placedTreatmentIndices.Count - 1);
            placed.RemoveAt(placed.Count - 1);
            return true;
        }

        void Search(int index) {
            if (validPlansFound >= maxPlansToEvaluate || stopwatch.ElapsedMilliseconds > 2000)
                return;

            int lowerBound = evaluator == null ? 0 : state!.LowerBound;

            // All treatments have been assigned.
            if (index == orderedTreatments.Count) {
                validPlansFound++;
                if (bestScore != long.MaxValue && lowerBound >= bestScore)
                    return;

                int score = evaluator == null ? 0 : evaluator.Evaluate(currentPlan);
                if (score < bestScore) {
                    bestScore = score;
                    bestPlacements = new List<Appointment>(placed);
                }
                return;
            }

            if (bestScore != long.MaxValue && lowerBound >= bestScore)
                return;

            Treatment treatment = orderedTreatments[index];
            int treatmentIdx = treatmentIndex[treatment];

            if (!dynamicDayOrdering) {
                foreach (var option in flatOptions[treatment]) {
                    if (!TryPlaceOption(option, index, treatmentIdx))
                        return;
                }
                return;
            }

            List<PlacementDayGroup> groups = options[treatment];
            int groupCount = groups.Count;
            var order = dayOrderBuffers[index];
            var priorities = dayPriorityBuffers[index];

            for (int i = 0; i < groupCount; i++) {
                order[i] = groups[i];
                priorities[i] = evaluator!.GetDayPriority(groups[i].Date, state!);
            }

            // Small insertion sort avoids allocations at every search node.
            for (int i = 1; i < groupCount; i++) {
                var groupToMove = order[i];
                int priorityToMove = priorities[i];
                int j = i - 1;
                while (j >= 0 && priorities[j] > priorityToMove) {
                    order[j + 1] = order[j];
                    priorities[j + 1] = priorities[j];
                    j--;
                }
                order[j + 1] = groupToMove;
                priorities[j + 1] = priorityToMove;
            }

            for (int groupIdx = 0; groupIdx < groupCount; groupIdx++) {
                foreach (var option in order[groupIdx].Options) {
                    if (!TryPlaceOption(option, index, treatmentIdx))
                        return;
                }
            }
        }

        Search(0);

        // --------------------------------------------------------
        // 6. No valid complete schedule
        // --------------------------------------------------------

        if (bestPlacements == null) {
            failureReason = "No possible placement combinations (null)!";
            return;
        }

        // --------------------------------------------------------
        // 7. Create final appointments
        // --------------------------------------------------------
        

        foreach (var p in bestPlacements) {
            //p.Id=;
            p.Status = "Zaplanowane";
            p.ScheduleId = cSchedule.Id;
            p.Schedule = cSchedule;
            cSchedule.Appointments.Add(p);
        }
        failureReason = "No failure";
    }

    private bool EmployeeAvailable(Employee employee, List<Appointment> appointments) {
        foreach (Appointment appointment in appointments) {
            if (appointment.EmployeeId == employee.Id)
                return false;
        }
        return true;
    }
    
    public List<Appointment> PossibleAppointments(
        List<Appointment> appointments, // All already existing appointments
        List<Room> rooms, // available rooms
        List<Employee> personel, // available employees
        Schedule cSchedule, //
        Treatment treatment, // treatment we look for 
        DateOnly start, // do not look earlier than...
        DateOnly end // do not look in or later ...
    ) {
        int length = (treatment.DurationMinutes + TimeBlockLength -1)/TimeBlockLength; // It's the same as Top(duration/timeBlockLenth)
        
        List<Appointment> output= new List<Appointment>();


        List<Appointment> allCustomerAppointments =
            appointments.Where(a => BelongsToCustomer(a, cSchedule.Stay.PatientId)).ToList();
        List<Treatment> allCustomerTreatments =
            allCustomerAppointments.Select(a => a.Treatment).ToList();
        allCustomerTreatments.Add(treatment);
        allCustomerTreatments = allCustomerTreatments.DistinctBy(a => a.Id).ToList();
        
        // TEMPORARY - remove this after adding support for custom groups in database
        var electrotherapyTreatmentsNames = new[]
        {
            "Jonoforeza",
            "Prądy diadynamiczne",
            "Prądy galwaniczne",
            "Prądy interferencyjne",
            "Prądy Kotza",
            "Prądy TENS",
            "Prądy Traberta"
        };
        foreach (var treat in allCustomerTreatments)
        {
            if(electrotherapyTreatmentsNames.Contains(treat.Name))
                TreatmentGroups.AddTreatmentToCustomGroup(treat, -1);
        }
        // END OF TEMPORARY PART
        
        DependencyGraph dependencyGraph = new DependencyGraph(allCustomerTreatments);

        rooms = CompatibleRooms(treatment,rooms);
        personel = CompatiblePersonnel(treatment, personel);
        
        for (DateOnly date = start; date <= end; date = date.AddDays(1)) {
            List<Appointment> todays = appointments.Where(a => a.Date == date).ToList();
            //List<Appointment> customerTodays = todays.Where(a => BelongsToCustomer(a, cSchedule.Stay.PatientId)).ToList();
            for (int block = 0; block < BlocksPerDay; block++) {
                List<Appointment> nows = todays.Where(a => block+length>=a.BlockFrom && block<=a.BlockTo).ToList();
                List<Appointment> customerNows = nows.Where(a => BelongsToCustomer(a, cSchedule.Stay.PatientId)).ToList();
                if(customerNows.Count > 0)
                    continue;
  
                if (!RespectsTreatmentConstraints(
                        treatment, date, block, block+length, allCustomerAppointments, dependencyGraph))
                    continue;

                foreach (Room room in rooms) {
                    int count = 0;
                    
                    Employee? leadEmployee=null;
                    
                    foreach (Appointment app in nows) {
                        if (app.RoomId == room.Id) {
                            count++;
                        }

                        if (app.BlockFrom == block) {
                            leadEmployee = app.Employee;
                        }
                    }

                    if (room.Capacity != null && room.Capacity <= count) continue;
                    if (count == 0) {
                        foreach (Employee employee in personel) {
                            if (EmployeeAvailable(employee, nows)) {
                                output.Add(new Appointment() {
                                    Treatment = treatment,
                                    TreatmentId = treatment.Id,
                                    Date = date,
                                    BlockFrom = block,
                                    BlockTo  = block+length,
                                    TimeFrom = GetTime(block),
                                    TimeTo = GetTime(block + length), 
                                    RoomId=room.Id,
                                    Room=room,
                                    Employee = employee,
                                    EmployeeId = employee.Id,
                                    Status = "Temprorary"
                                });
                            }
                        }
                    } else {
                        if(leadEmployee != null)
                            output.Add(new Appointment() {
                                Treatment = treatment,
                                TreatmentId = treatment.Id,
                                Date = date,
                                BlockFrom = block,
                                BlockTo  = block+length,
                                TimeFrom = GetTime(block),
                                TimeTo = GetTime(block + length), 
                                RoomId=room.Id,
                                Room=room,
                                Employee = leadEmployee,
                                EmployeeId = leadEmployee.Id,
                                Status = "Temprorary"
                            });
                    }
                }
            }
        }

        return output;
    }
    
}
