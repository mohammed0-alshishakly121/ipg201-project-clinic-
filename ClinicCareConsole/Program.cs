using System;
using System.Collections.Generic;
using System.Linq;

namespace ClinicCareConsole;

public delegate void CaseAlertHandler(ClinicCase caseItem, string message);

public interface IClinicOperation
{
    string Code { get; }
    string PatientName { get; }
    string Department { get; }
    void Register();
    string BuildSummary();
}

public abstract class ClinicCase : IClinicOperation
{
    private static int _nextNumber = 1000;

    private readonly string _code;
    private string _patientName;
    private int _age;
    private decimal _baseCost;
    private string _status;

    public event CaseAlertHandler? AlertRaised;

    public string Code => _code;
    public string PatientName => _patientName;
    public int Age => _age;
    public DateTime CreatedAt { get; }
    public decimal BaseCost => _baseCost;
    public string Status => _status;
    public static int CreatedCases { get; private set; }

    public abstract string Department { get; }
    public abstract int PriorityScore { get; }

    protected ClinicCase(string patientName, int age, decimal baseCost)
    {
        _code = "CL-" + _nextNumber++;
        _patientName = ValidationTools.NormalizeName(patientName);
        _age = ValidationTools.ValidateAge(age);
        _baseCost = ValidationTools.ValidateMoney(baseCost, "base cost");
        _status = "New";
        CreatedAt = DateTime.Now;
        CreatedCases++;
    }

    public virtual void Register()
    {
        SetStatus("Registered");
    }

    public abstract string BuildSummary();

    protected void SetStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            _status = "Unknown";
            return;
        }

        _status = status.Trim();
    }

    protected void UpdateBaseCost(decimal newValue)
    {
        _baseCost = ValidationTools.ValidateMoney(newValue, "base cost");
    }

    protected void RaiseAlert(string message)
    {
        AlertRaised?.Invoke(this, message);
    }
}

public sealed class AdmissionCase : ClinicCase
{
    private int _stayDays;
    private string _roomType;

    public int StayDays => _stayDays;
    public string RoomType => _roomType;
    public override string Department => "Admission";
    public override int PriorityScore => _stayDays >= 5 ? 90 : 55;

    public AdmissionCase(string patientName, int age, int stayDays, string roomType)
        : base(patientName, age, stayDays * 35m)
    {
        _stayDays = ValidationTools.ValidateRange(stayDays, 1, 30, "stay days");
        _roomType = ValidationTools.NormalizeName(roomType);
        UpdateBaseCost(_stayDays * RoomPrice());
    }

    public override void Register()
    {
        SetStatus("Bed Reserved");

        if (PriorityScore >= 85)
        {
            RaiseAlert("Long stay admission requires early bed management review.");
        }
    }

    public override string BuildSummary()
    {
        return $"{Code} | {PatientName} | {Department} | {RoomType} room, {StayDays} day(s) | Cost {BaseCost:0.00} | {Status}";
    }

    private decimal RoomPrice()
    {
        return _roomType.Equals("Private", StringComparison.OrdinalIgnoreCase) ? 70m : 35m;
    }
}

public sealed class LabCase : ClinicCase
{
    private string _testName;
    private bool _urgent;

    public string TestName => _testName;
    public bool Urgent => _urgent;
    public override string Department => "Laboratory";
    public override int PriorityScore => _urgent ? 95 : 50;

    public LabCase(string patientName, int age, string testName, bool urgent)
        : base(patientName, age, urgent ? 45m : 25m)
    {
        _testName = ValidationTools.NormalizeName(testName);
        _urgent = urgent;
    }

    public override void Register()
    {
        SetStatus(_urgent ? "Urgent Test Queued" : "Test Queued");

        if (_urgent)
        {
            RaiseAlert("Urgent laboratory case must be processed before regular tests.");
        }
    }

    public override string BuildSummary()
    {
        string mode = _urgent ? "Urgent" : "Normal";
        return $"{Code} | {PatientName} | {Department} | {TestName} test | {mode} | Cost {BaseCost:0.00} | {Status}";
    }
}

public sealed class MedicationCase : ClinicCase
{
    private string _medicineName;
    private int _dailyDose;
    private int _treatmentDays;
    private bool _controlledDrug;

    public string MedicineName => _medicineName;
    public int DailyDose => _dailyDose;
    public int TreatmentDays => _treatmentDays;
    public bool ControlledDrug => _controlledDrug;
    public override string Department => "Pharmacy";
    public override int PriorityScore => _controlledDrug ? 88 : 45;

    public MedicationCase(string patientName, int age, string medicineName, int dailyDose, int treatmentDays, bool controlledDrug)
        : base(patientName, age, 0m)
    {
        _medicineName = ValidationTools.NormalizeName(medicineName);
        _dailyDose = ValidationTools.ValidateRange(dailyDose, 1, 6, "daily dose");
        _treatmentDays = ValidationTools.ValidateRange(treatmentDays, 1, 60, "treatment days");
        _controlledDrug = controlledDrug;
        UpdateBaseCost(_dailyDose * _treatmentDays * 4m);
    }

    public override void Register()
    {
        SetStatus(_controlledDrug ? "Needs Pharmacist Approval" : "Ready For Dispensing");

        if (_controlledDrug)
        {
            RaiseAlert("Controlled medication needs pharmacist approval before dispensing.");
        }
    }

    public override string BuildSummary()
    {
        string approval = _controlledDrug ? "Required" : "Not needed";
        return $"{Code} | {PatientName} | {Department} | {MedicineName} | Approval {approval} | Cost {BaseCost:0.00} | {Status}";
    }
}

public sealed class ClinicQueue
{
    private readonly List<ClinicCase> _cases = new();

    public IReadOnlyList<ClinicCase> Cases => _cases.AsReadOnly();

    public void AddCase(ClinicCase caseItem)
    {
        caseItem.AlertRaised += OnCaseAlertRaised;
        _cases.Add(caseItem);
    }

    public void RegisterAll()
    {
        if (_cases.Count == 0)
        {
            Console.WriteLine("No cases found. Add cases first.");
            return;
        }

        foreach (ClinicCase caseItem in _cases)
        {
            caseItem.Register();
            Console.WriteLine(caseItem.BuildSummary());
        }
    }

    public void PrintFullReport()
    {
        Console.WriteLine("\n==================== CLINIC CASE REPORT ====================");

        if (_cases.Count == 0)
        {
            Console.WriteLine("No cases have been entered yet.");
            return;
        }

        foreach (ClinicCase caseItem in _cases.OrderByDescending(c => c.PriorityScore))
        {
            Console.WriteLine(caseItem.BuildSummary());
        }

        Console.WriteLine("-------------------------------------------------------------");
        Console.WriteLine($"Total cases created       : {ClinicCase.CreatedCases}");
        Console.WriteLine($"Cases inside queue        : {ClinicStatistics.TotalCases(_cases)}");
        Console.WriteLine($"High priority cases       : {ClinicStatistics.HighPriorityCases(_cases)}");
        Console.WriteLine($"Total estimated cost      : {ClinicStatistics.TotalEstimatedCost(_cases):0.00}");
        Console.WriteLine("=============================================================\n");
    }

    private void OnCaseAlertRaised(ClinicCase caseItem, string message)
    {
        Console.WriteLine($"[EVENT ALERT] {caseItem.Code} - {caseItem.PatientName}: {message}");
    }
}

public static class ValidationTools
{
    public static string NormalizeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Text value cannot be empty.");
        }

        return value.Trim();
    }

    public static int ValidateAge(int age)
    {
        return ValidateRange(age, 1, 120, "age");
    }

    public static int ValidateRange(int value, int min, int max, string fieldName)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(fieldName, $"{fieldName} must be between {min} and {max}.");
        }

        return value;
    }

    public static decimal ValidateMoney(decimal value, string fieldName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(fieldName, $"{fieldName} cannot be negative.");
        }

        return value;
    }

    public static bool ReadYesNo(string message)
    {
        Console.Write(message + " (y/n): ");
        string? input = Console.ReadLine();
        return input != null && input.Trim().Equals("y", StringComparison.OrdinalIgnoreCase);
    }

    public static int ReadInt(string message, int min, int max)
    {
        while (true)
        {
            Console.Write(message + $" [{min}-{max}]: ");
            string? input = Console.ReadLine();

            if (int.TryParse(input, out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine("Invalid number. Please try again.");
        }
    }

    public static string ReadText(string message)
    {
        while (true)
        {
            Console.Write(message + ": ");
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            Console.WriteLine("Value cannot be empty. Please try again.");
        }
    }
}

public static class ClinicStatistics
{
    public static int TotalCases(IReadOnlyList<ClinicCase> cases)
    {
        return cases.Count;
    }

    public static int HighPriorityCases(IReadOnlyList<ClinicCase> cases)
    {
        return cases.Count(c => c.PriorityScore >= 85);
    }

    public static decimal TotalEstimatedCost(IReadOnlyList<ClinicCase> cases)
    {
        return cases.Sum(c => c.BaseCost);
    }
}

internal static class Program
{
    private static readonly ClinicQueue Queue = new();

    private static void Main()
    {
        Console.Title = "ClinicCare Console";
        bool running = true;

        while (running)
        {
            PrintMenu();
            Console.Write("Choose option: ");
            string? choice = Console.ReadLine();

            try
            {
                switch (choice)
                {
                    case "1":
                        LoadSampleData();
                        break;
                    case "2":
                        AddAdmissionCase();
                        break;
                    case "3":
                        AddLabCase();
                        break;
                    case "4":
                        AddMedicationCase();
                        break;
                    case "5":
                        Queue.RegisterAll();
                        break;
                    case "6":
                        Queue.PrintFullReport();
                        break;
                    case "0":
                        running = false;
                        break;
                    default:
                        Console.WriteLine("Unknown option. Please select a valid menu number.");
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Operation failed: " + ex.Message);
            }
        }

        Console.WriteLine("Application closed.");
    }

    private static void PrintMenu()
    {
        Console.WriteLine();
        Console.WriteLine("==================== CLINICCARE CONSOLE ====================");
        Console.WriteLine("1. Load sample data");
        Console.WriteLine("2. Add admission case");
        Console.WriteLine("3. Add laboratory case");
        Console.WriteLine("4. Add medication case");
        Console.WriteLine("5. Register and process all cases");
        Console.WriteLine("6. Print full report");
        Console.WriteLine("0. Exit");
        Console.WriteLine("============================================================");
    }

    private static void LoadSampleData()
    {
        Queue.AddCase(new AdmissionCase("Mohammad", 42, 6, "Private"));
        Queue.AddCase(new LabCase("Rama", 28, "CBC", true));
        Queue.AddCase(new MedicationCase("Lina", 35, "Warfarin", 2, 14, true));
        Queue.AddCase(new LabCase("Omar", 19, "Glucose", false));

        Console.WriteLine("Sample data loaded successfully.");
    }

    private static void AddAdmissionCase()
    {
        string patient = ValidationTools.ReadText("Patient name");
        int age = ValidationTools.ReadInt("Patient age", 1, 120);
        int days = ValidationTools.ReadInt("Stay days", 1, 30);
        string room = ValidationTools.ReadText("Room type (Shared/Private)");

        Queue.AddCase(new AdmissionCase(patient, age, days, room));
        Console.WriteLine("Admission case added.");
    }

    private static void AddLabCase()
    {
        string patient = ValidationTools.ReadText("Patient name");
        int age = ValidationTools.ReadInt("Patient age", 1, 120);
        string test = ValidationTools.ReadText("Test name");
        bool urgent = ValidationTools.ReadYesNo("Is it urgent");

        Queue.AddCase(new LabCase(patient, age, test, urgent));
        Console.WriteLine("Laboratory case added.");
    }

    private static void AddMedicationCase()
    {
        string patient = ValidationTools.ReadText("Patient name");
        int age = ValidationTools.ReadInt("Patient age", 1, 120);
        string medicine = ValidationTools.ReadText("Medicine name");
        int dose = ValidationTools.ReadInt("Daily dose", 1, 6);
        int days = ValidationTools.ReadInt("Treatment days", 1, 60);
        bool controlled = ValidationTools.ReadYesNo("Controlled drug");

        Queue.AddCase(new MedicationCase(patient, age, medicine, dose, days, controlled));
        Console.WriteLine("Medication case added.");
    }
}
