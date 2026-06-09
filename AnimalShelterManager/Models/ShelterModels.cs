namespace AnimalShelterManager.Models;

public sealed class Animal
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public string Sex { get; set; } = string.Empty;
    public DateTime? BirthDate { get; set; }
    public DateTime ArrivalDate { get; set; } = DateTime.Today;
    public string Status { get; set; } = "В приюте";
    public string? PhotoPath { get; set; }
    public string Notes { get; set; } = string.Empty;
    public int? CurrentOwnerId { get; set; }
    public string CurrentOwner { get; set; } = string.Empty;

    public string AgeText
    {
        get
        {
            if (BirthDate is null)
            {
                return "не указан";
            }

            var years = DateTime.Today.Year - BirthDate.Value.Year;
            if (BirthDate.Value.Date > DateTime.Today.AddYears(-years))
            {
                years--;
            }

            return years <= 0 ? "до 1 года" : $"{years} г.";
        }
    }
}

public sealed class Owner
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int ActiveAdoptions { get; set; }
}

public sealed class Veterinarian
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int PlannedVaccinations { get; set; }
}

public sealed class AdoptionRecord
{
    public int Id { get; set; }
    public int AnimalId { get; set; }
    public int OwnerId { get; set; }
    public string AnimalName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public DateTime AdoptionDate { get; set; } = DateTime.Today;
    public DateTime? ReturnDate { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string StatusText => ReturnDate is null ? "Действует" : "Возврат";
}

public sealed class VaccinationRecord
{
    public int Id { get; set; }
    public int AnimalId { get; set; }
    public int? VeterinarianId { get; set; }
    public string AnimalName { get; set; } = string.Empty;
    public string VaccineName { get; set; } = string.Empty;
    public DateTime VaccinationDate { get; set; } = DateTime.Today;
    public DateTime? NextDueDate { get; set; }
    public string Veterinarian { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public sealed class ChartPoint
{
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
}

public sealed class DashboardStats
{
    public int TotalAnimals { get; set; }
    public int AvailableAnimals { get; set; }
    public int AdoptedAnimals { get; set; }
    public int Owners { get; set; }
    public int OverdueVaccinations { get; set; }
}

public sealed class ReportRow
{
    public string Column1 { get; set; } = string.Empty;
    public string Column2 { get; set; } = string.Empty;
    public string Column3 { get; set; } = string.Empty;
}
