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
        // 3. Generate all possible placements
        // --------------------------------------------------------

        Dictionary<int, List<Appointment>> options = new();

        foreach (var treatment in treatments) {
            int length = (treatment.DurationMinutes + TimeBlockLength -1)/TimeBlockLength; // It's the same as Top(duration/timeBlockLenth)
            if (length <= 0 ||
                length > BlocksPerDay) {
                failureReason = "Can't allocate enough time for user ("+length.ToString()+" blocks)!";
                return;
            }

            List<Room> availableRooms =
                CompatibleRooms(treatment, rooms);

            List<Employee> availablePersonnel =
                CompatiblePersonnel(treatment, personnel);

            if (availableRooms.Count == 0 ||
                availablePersonnel.Count == 0) {
                failureReason = "No available personel!";
                return;
            }

            List<Appointment> possible = new();

            foreach (DateOnly day in days) {
                for (int start = 0; start <= BlocksPerDay - length; start++)
                {
                    int end = start + length;

                    if (IsBlocked(day, start, end, blocksTaken))
                        continue;

                    foreach (var room in availableRooms) {
                        foreach (var employee in availablePersonnel) {
                            possible.Add(new Appointment() {
                                //Id = 0,
                                Treatment = treatment,
                                TreatmentId = treatment.Id,
                                Date = day,
                                BlockFrom = start,
                                BlockTo  = end,
                                RoomId=room.Id,
                                Room=room,
                                Employee = employee,
                                EmployeeId = employee.Id,
                                Status = "Temprorary"
                            });
                        }
                    }
                }
            }

            options[treatment.Id] = possible;

            if (possible.Count == 0) {
                failureReason = "No possible placement combinations!";
                return;
            }
        }

        // --------------------------------------------------------
        // 4. Order treatments by number of possible placements
        // --------------------------------------------------------

        List<Treatment> orderedTreatments = treatments
            .OrderBy(t => options[t.Id].Count)
            .ToList();

        // --------------------------------------------------------
        // 5. Backtracking search
        // --------------------------------------------------------

        List<Appointment> placed = new();

        List<Appointment> bestPlacements = new();
        double bestScore = double.PositiveInfinity;
        int validPlansFound = 0;
        const int maxPlansToEvaluate = 2000; // time limit for planning
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        void Search(int index) {
            if (validPlansFound >= maxPlansToEvaluate || stopwatch.ElapsedMilliseconds > 2000)
                return;
            // All treatments have been assigned.
            if (index == orderedTreatments.Count) {
                List<Appointment> candidate = new();

                foreach (var p in placed) {
                    candidate.Add(p);
                    p.TimeFrom = GetTime(p.BlockFrom);
                    p.TimeTo = GetTime(p.BlockTo);
                }

                double score = (evaluator == null) ? (0) : (evaluator.Evaluate(customerAppointments.Concat(candidate).ToList()));

                if (score < bestScore) {
                    bestScore = score;
                    bestPlacements = new List<Appointment>(placed);
                }

                return;
            }

            Treatment treatment = orderedTreatments[index];

            foreach (var p in options[treatment.Id]) {
                if (!CustomerIsAvailable(
                    p.Date, p.BlockFrom, p.BlockTo,
                    customerAppointments, placed))
                    continue;

                if (!RoomHasCapacity(
                    p.Room, p.Date, p.BlockFrom, p.BlockTo,
                    appointments, placed))
                    continue;

                if (!EmployeeIsAvailable(
                    p.Employee, p.Room, p.Date,
                    p.BlockFrom, p.BlockTo, appointments, placed))
                    continue;

                if (!RespectsTreatmentConstraints(treatment, p.Date, p.BlockFrom, p.BlockTo, customerAppointments.Concat(placed).ToList(), dependencyGraph))
                    continue;

                placed.Add(p);

                Search(index + 1);

                placed.RemoveAt(placed.Count - 1);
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
