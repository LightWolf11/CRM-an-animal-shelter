using AnimalShelterManager.Models;
using Microsoft.Data.Sqlite;
using System.IO;

namespace AnimalShelterManager.Data;

public sealed class ShelterRepository
{
    private readonly string _connectionString;

    public ShelterRepository()
    {
        var dataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");
        Directory.CreateDirectory(dataDirectory);

        var databasePath = Path.Combine(dataDirectory, "shelter.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString();

        Initialize();
    }

    public string PhotosDirectory
    {
        get
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "Photos");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    public IReadOnlyList<Animal> GetAnimals(string? search = null, string? species = null, string? status = null)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.Id, a.Name, a.Species, a.Breed, a.Sex, a.BirthDate, a.ArrivalDate,
                   a.Status, a.PhotoPath, a.Notes, o.Id AS CurrentOwnerId, COALESCE(o.FullName, '') AS CurrentOwner
            FROM Animals a
            LEFT JOIN Adoptions ad ON ad.AnimalId = a.Id AND ad.ReturnDate IS NULL
            LEFT JOIN Owners o ON o.Id = ad.OwnerId
            WHERE (@Search = '' OR a.Name LIKE @SearchPattern OR a.Species LIKE @SearchPattern
                   OR a.Breed LIKE @SearchPattern OR a.Notes LIKE @SearchPattern)
              AND (@Species = '' OR a.Species = @Species)
              AND (@Status = '' OR a.Status = @Status)
            ORDER BY a.Name;
            """;
        Add(command, "@Search", search?.Trim() ?? string.Empty);
        Add(command, "@SearchPattern", $"%{search?.Trim() ?? string.Empty}%");
        Add(command, "@Species", species == "Все" ? string.Empty : species?.Trim() ?? string.Empty);
        Add(command, "@Status", status == "Все" ? string.Empty : status?.Trim() ?? string.Empty);

        var animals = new List<Animal>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            animals.Add(new Animal
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Species = reader.GetString(2),
                Breed = reader.GetString(3),
                Sex = reader.GetString(4),
                BirthDate = ReadDate(reader, 5),
                ArrivalDate = ReadDate(reader, 6) ?? DateTime.Today,
                Status = reader.GetString(7),
                PhotoPath = reader.IsDBNull(8) ? null : reader.GetString(8),
                Notes = reader.GetString(9),
                CurrentOwnerId = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                CurrentOwner = reader.GetString(11)
            });
        }

        return animals;
    }

    public IReadOnlyList<string> GetSpecies()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT Species FROM Animals WHERE Species <> '' ORDER BY Species;";

        var species = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            species.Add(reader.GetString(0));
        }

        return species;
    }

    public void SaveAnimal(Animal animal)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        if (animal.Id == 0)
        {
            command.CommandText = """
                INSERT INTO Animals (Name, Species, Breed, Sex, BirthDate, ArrivalDate, Status, PhotoPath, Notes)
                VALUES (@Name, @Species, @Breed, @Sex, @BirthDate, @ArrivalDate, @Status, @PhotoPath, @Notes);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE Animals
                SET Name = @Name,
                    Species = @Species,
                    Breed = @Breed,
                    Sex = @Sex,
                    BirthDate = @BirthDate,
                    ArrivalDate = @ArrivalDate,
                    Status = @Status,
                    PhotoPath = @PhotoPath,
                    Notes = @Notes
                WHERE Id = @Id;
                """;
            Add(command, "@Id", animal.Id);
        }

        Add(command, "@Name", animal.Name);
        Add(command, "@Species", animal.Species);
        Add(command, "@Breed", animal.Breed);
        Add(command, "@Sex", animal.Sex);
        Add(command, "@BirthDate", FormatDate(animal.BirthDate));
        Add(command, "@ArrivalDate", FormatDate(animal.ArrivalDate));
        Add(command, "@Status", animal.Status);
        Add(command, "@PhotoPath", animal.PhotoPath);
        Add(command, "@Notes", animal.Notes);
        command.ExecuteNonQuery();

        if (animal.Id == 0)
        {
            command.CommandText = "SELECT last_insert_rowid();";
            command.Parameters.Clear();
            animal.Id = Convert.ToInt32(command.ExecuteScalar());
        }
    }

    public void AssignAnimalOwner(int animalId, int ownerId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        using var closeCommand = connection.CreateCommand();
        closeCommand.Transaction = transaction;
        closeCommand.CommandText = """
            UPDATE Adoptions
            SET ReturnDate = @ReturnDate
            WHERE AnimalId = @AnimalId
              AND ReturnDate IS NULL
              AND OwnerId <> @OwnerId;
            """;
        Add(closeCommand, "@ReturnDate", FormatDate(DateTime.Today));
        Add(closeCommand, "@AnimalId", animalId);
        Add(closeCommand, "@OwnerId", ownerId);
        closeCommand.ExecuteNonQuery();

        using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = """
            INSERT INTO Adoptions (AnimalId, OwnerId, AdoptionDate, ReturnDate, Notes)
            SELECT @AnimalId, @OwnerId, @AdoptionDate, NULL, @Notes
            WHERE NOT EXISTS (
                SELECT 1
                FROM Adoptions
                WHERE AnimalId = @AnimalId
                  AND OwnerId = @OwnerId
                  AND ReturnDate IS NULL
            );
            """;
        Add(insertCommand, "@AnimalId", animalId);
        Add(insertCommand, "@OwnerId", ownerId);
        Add(insertCommand, "@AdoptionDate", FormatDate(DateTime.Today));
        Add(insertCommand, "@Notes", "Назначено из карточки животного");
        insertCommand.ExecuteNonQuery();

        using var statusCommand = connection.CreateCommand();
        statusCommand.Transaction = transaction;
        statusCommand.CommandText = "UPDATE Animals SET Status = 'Усыновлён' WHERE Id = @AnimalId;";
        Add(statusCommand, "@AnimalId", animalId);
        statusCommand.ExecuteNonQuery();

        transaction.Commit();
    }

    public void CloseActiveAdoption(int animalId, string status)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        using var closeCommand = connection.CreateCommand();
        closeCommand.Transaction = transaction;
        closeCommand.CommandText = """
            UPDATE Adoptions
            SET ReturnDate = @ReturnDate
            WHERE AnimalId = @AnimalId
              AND ReturnDate IS NULL;
            """;
        Add(closeCommand, "@ReturnDate", FormatDate(DateTime.Today));
        Add(closeCommand, "@AnimalId", animalId);
        closeCommand.ExecuteNonQuery();

        using var statusCommand = connection.CreateCommand();
        statusCommand.Transaction = transaction;
        statusCommand.CommandText = "UPDATE Animals SET Status = @Status WHERE Id = @AnimalId;";
        Add(statusCommand, "@Status", status);
        Add(statusCommand, "@AnimalId", animalId);
        statusCommand.ExecuteNonQuery();

        transaction.Commit();
    }

    public void DeleteAnimal(int id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Animals WHERE Id = @Id;";
        Add(command, "@Id", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<Owner> GetOwners(string? search = null)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT o.Id, o.FullName, o.Phone, o.Email, o.Address, o.Notes,
                   COUNT(ad.Id) AS ActiveAdoptions
            FROM Owners o
            LEFT JOIN Adoptions ad ON ad.OwnerId = o.Id AND ad.ReturnDate IS NULL
            WHERE (@Search = '' OR o.FullName LIKE @SearchPattern OR o.Phone LIKE @SearchPattern
                   OR o.Email LIKE @SearchPattern OR o.Address LIKE @SearchPattern)
            GROUP BY o.Id, o.FullName, o.Phone, o.Email, o.Address, o.Notes
            ORDER BY o.FullName;
            """;
        Add(command, "@Search", search?.Trim() ?? string.Empty);
        Add(command, "@SearchPattern", $"%{search?.Trim() ?? string.Empty}%");

        var owners = new List<Owner>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            owners.Add(new Owner
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Phone = reader.GetString(2),
                Email = reader.GetString(3),
                Address = reader.GetString(4),
                Notes = reader.GetString(5),
                ActiveAdoptions = reader.GetInt32(6)
            });
        }

        return owners;
    }

    public void SaveOwner(Owner owner)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        if (owner.Id == 0)
        {
            command.CommandText = """
                INSERT INTO Owners (FullName, Phone, Email, Address, Notes)
                VALUES (@FullName, @Phone, @Email, @Address, @Notes);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE Owners
                SET FullName = @FullName,
                    Phone = @Phone,
                    Email = @Email,
                    Address = @Address,
                    Notes = @Notes
                WHERE Id = @Id;
                """;
            Add(command, "@Id", owner.Id);
        }

        Add(command, "@FullName", owner.FullName);
        Add(command, "@Phone", owner.Phone);
        Add(command, "@Email", owner.Email);
        Add(command, "@Address", owner.Address);
        Add(command, "@Notes", owner.Notes);
        command.ExecuteNonQuery();
    }

    public void DeleteOwner(int id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Owners WHERE Id = @Id;";
        Add(command, "@Id", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<Veterinarian> GetVeterinarians(string? search = null)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT v.Id, v.FullName, v.Phone, v.Email, v.Specialization, v.Notes,
                   COUNT(vc.Id) AS PlannedVaccinations
            FROM Veterinarians v
            LEFT JOIN Vaccinations vc ON vc.VeterinarianId = v.Id
                AND vc.NextDueDate IS NOT NULL
                AND vc.NextDueDate >= date('now')
            WHERE (@Search = '' OR v.FullName LIKE @SearchPattern OR v.Phone LIKE @SearchPattern
                   OR v.Email LIKE @SearchPattern OR v.Specialization LIKE @SearchPattern)
            GROUP BY v.Id, v.FullName, v.Phone, v.Email, v.Specialization, v.Notes
            ORDER BY v.FullName;
            """;
        Add(command, "@Search", search?.Trim() ?? string.Empty);
        Add(command, "@SearchPattern", $"%{search?.Trim() ?? string.Empty}%");

        var veterinarians = new List<Veterinarian>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            veterinarians.Add(new Veterinarian
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Phone = reader.GetString(2),
                Email = reader.GetString(3),
                Specialization = reader.GetString(4),
                Notes = reader.GetString(5),
                PlannedVaccinations = reader.GetInt32(6)
            });
        }

        return veterinarians;
    }

    public void SaveVeterinarian(Veterinarian veterinarian)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        if (veterinarian.Id == 0)
        {
            command.CommandText = """
                INSERT INTO Veterinarians (FullName, Phone, Email, Specialization, Notes)
                VALUES (@FullName, @Phone, @Email, @Specialization, @Notes);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE Veterinarians
                SET FullName = @FullName,
                    Phone = @Phone,
                    Email = @Email,
                    Specialization = @Specialization,
                    Notes = @Notes
                WHERE Id = @Id;
                """;
            Add(command, "@Id", veterinarian.Id);
        }

        Add(command, "@FullName", veterinarian.FullName);
        Add(command, "@Phone", veterinarian.Phone);
        Add(command, "@Email", veterinarian.Email);
        Add(command, "@Specialization", veterinarian.Specialization);
        Add(command, "@Notes", veterinarian.Notes);
        command.ExecuteNonQuery();
    }

    public void DeleteVeterinarian(int id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Veterinarians WHERE Id = @Id;";
        Add(command, "@Id", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<AdoptionRecord> GetAdoptions()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ad.Id, ad.AnimalId, ad.OwnerId, a.Name, o.FullName,
                   ad.AdoptionDate, ad.ReturnDate, ad.Notes
            FROM Adoptions ad
            JOIN Animals a ON a.Id = ad.AnimalId
            JOIN Owners o ON o.Id = ad.OwnerId
            ORDER BY ad.AdoptionDate DESC, ad.Id DESC;
            """;

        var adoptions = new List<AdoptionRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            adoptions.Add(new AdoptionRecord
            {
                Id = reader.GetInt32(0),
                AnimalId = reader.GetInt32(1),
                OwnerId = reader.GetInt32(2),
                AnimalName = reader.GetString(3),
                OwnerName = reader.GetString(4),
                AdoptionDate = ReadDate(reader, 5) ?? DateTime.Today,
                ReturnDate = ReadDate(reader, 6),
                Notes = reader.GetString(7)
            });
        }

        return adoptions;
    }

    public void SaveAdoption(AdoptionRecord adoption)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        if (adoption.Id == 0)
        {
            command.CommandText = """
                INSERT INTO Adoptions (AnimalId, OwnerId, AdoptionDate, ReturnDate, Notes)
                VALUES (@AnimalId, @OwnerId, @AdoptionDate, @ReturnDate, @Notes);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE Adoptions
                SET AnimalId = @AnimalId,
                    OwnerId = @OwnerId,
                    AdoptionDate = @AdoptionDate,
                    ReturnDate = @ReturnDate,
                    Notes = @Notes
                WHERE Id = @Id;
                """;
            Add(command, "@Id", adoption.Id);
        }

        Add(command, "@AnimalId", adoption.AnimalId);
        Add(command, "@OwnerId", adoption.OwnerId);
        Add(command, "@AdoptionDate", FormatDate(adoption.AdoptionDate));
        Add(command, "@ReturnDate", FormatDate(adoption.ReturnDate));
        Add(command, "@Notes", adoption.Notes);
        command.ExecuteNonQuery();

        using var statusCommand = connection.CreateCommand();
        statusCommand.Transaction = transaction;
        statusCommand.CommandText = "UPDATE Animals SET Status = @Status WHERE Id = @AnimalId;";
        Add(statusCommand, "@Status", adoption.ReturnDate is null ? "Усыновлён" : "В приюте");
        Add(statusCommand, "@AnimalId", adoption.AnimalId);
        statusCommand.ExecuteNonQuery();

        transaction.Commit();
    }

    public void DeleteAdoption(int id, int animalId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        using var deleteCommand = connection.CreateCommand();
        deleteCommand.Transaction = transaction;
        deleteCommand.CommandText = "DELETE FROM Adoptions WHERE Id = @Id;";
        Add(deleteCommand, "@Id", id);
        deleteCommand.ExecuteNonQuery();

        using var statusCommand = connection.CreateCommand();
        statusCommand.Transaction = transaction;
        statusCommand.CommandText = """
            UPDATE Animals
            SET Status = CASE
                WHEN EXISTS (SELECT 1 FROM Adoptions WHERE AnimalId = @AnimalId AND ReturnDate IS NULL)
                THEN 'Усыновлён'
                ELSE 'В приюте'
            END
            WHERE Id = @AnimalId;
            """;
        Add(statusCommand, "@AnimalId", animalId);
        statusCommand.ExecuteNonQuery();

        transaction.Commit();
    }

    public IReadOnlyList<VaccinationRecord> GetVaccinations(string? search = null)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT v.Id, v.AnimalId, v.VeterinarianId, a.Name, v.VaccineName, v.VaccinationDate,
                   v.NextDueDate, COALESCE(vet.FullName, v.Veterinarian, '') AS Veterinarian, v.Notes
            FROM Vaccinations v
            JOIN Animals a ON a.Id = v.AnimalId
            LEFT JOIN Veterinarians vet ON vet.Id = v.VeterinarianId
            WHERE (@Search = '' OR a.Name LIKE @SearchPattern OR v.VaccineName LIKE @SearchPattern
                   OR v.Veterinarian LIKE @SearchPattern OR vet.FullName LIKE @SearchPattern)
            ORDER BY COALESCE(v.NextDueDate, v.VaccinationDate) DESC;
            """;
        Add(command, "@Search", search?.Trim() ?? string.Empty);
        Add(command, "@SearchPattern", $"%{search?.Trim() ?? string.Empty}%");

        var vaccinations = new List<VaccinationRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            vaccinations.Add(new VaccinationRecord
            {
                Id = reader.GetInt32(0),
                AnimalId = reader.GetInt32(1),
                VeterinarianId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                AnimalName = reader.GetString(3),
                VaccineName = reader.GetString(4),
                VaccinationDate = ReadDate(reader, 5) ?? DateTime.Today,
                NextDueDate = ReadDate(reader, 6),
                Veterinarian = reader.GetString(7),
                Notes = reader.GetString(8)
            });
        }

        return vaccinations;
    }

    public void SaveVaccination(VaccinationRecord vaccination)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        if (vaccination.Id == 0)
        {
            command.CommandText = """
                INSERT INTO Vaccinations (AnimalId, VeterinarianId, VaccineName, VaccinationDate, NextDueDate, Veterinarian, Notes)
                VALUES (@AnimalId, @VeterinarianId, @VaccineName, @VaccinationDate, @NextDueDate, @Veterinarian, @Notes);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE Vaccinations
                SET AnimalId = @AnimalId,
                    VeterinarianId = @VeterinarianId,
                    VaccineName = @VaccineName,
                    VaccinationDate = @VaccinationDate,
                    NextDueDate = @NextDueDate,
                    Veterinarian = @Veterinarian,
                    Notes = @Notes
                WHERE Id = @Id;
                """;
            Add(command, "@Id", vaccination.Id);
        }

        Add(command, "@AnimalId", vaccination.AnimalId);
        Add(command, "@VeterinarianId", vaccination.VeterinarianId);
        Add(command, "@VaccineName", vaccination.VaccineName);
        Add(command, "@VaccinationDate", FormatDate(vaccination.VaccinationDate));
        Add(command, "@NextDueDate", FormatDate(vaccination.NextDueDate));
        Add(command, "@Veterinarian", vaccination.Veterinarian);
        Add(command, "@Notes", vaccination.Notes);
        command.ExecuteNonQuery();
    }

    public void DeleteVaccination(int id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Vaccinations WHERE Id = @Id;";
        Add(command, "@Id", id);
        command.ExecuteNonQuery();
    }

    public DashboardStats GetDashboardStats()
    {
        using var connection = OpenConnection();

        return new DashboardStats
        {
            TotalAnimals = ExecuteInt(connection, "SELECT COUNT(*) FROM Animals;"),
            AvailableAnimals = ExecuteInt(connection, "SELECT COUNT(*) FROM Animals WHERE Status = 'В приюте';"),
            AdoptedAnimals = ExecuteInt(connection, "SELECT COUNT(*) FROM Animals WHERE Status = 'Усыновлён';"),
            Owners = ExecuteInt(connection, "SELECT COUNT(*) FROM Owners;"),
            OverdueVaccinations = ExecuteInt(connection, "SELECT COUNT(*) FROM Vaccinations WHERE NextDueDate IS NOT NULL AND NextDueDate < date('now');")
        };
    }

    public IReadOnlyList<ChartPoint> GetSpeciesStats()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Species, COUNT(*)
            FROM Animals
            GROUP BY Species
            ORDER BY COUNT(*) DESC, Species;
            """;

        return ReadChartPoints(command);
    }

    public IReadOnlyList<ChartPoint> GetStatusStats()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Status, COUNT(*)
            FROM Animals
            GROUP BY Status
            ORDER BY COUNT(*) DESC, Status;
            """;

        return ReadChartPoints(command);
    }

    public IReadOnlyList<ReportRow> GetReportRows(string reportType)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = reportType switch
        {
            "История усыновления" => """
                SELECT a.Name, o.FullName, ad.AdoptionDate || CASE WHEN ad.ReturnDate IS NULL THEN ' - действует' ELSE ' - возврат ' || ad.ReturnDate END
                FROM Adoptions ad
                JOIN Animals a ON a.Id = ad.AnimalId
                JOIN Owners o ON o.Id = ad.OwnerId
                ORDER BY ad.AdoptionDate DESC;
                """,
            "Ближайшие вакцинации" => """
                SELECT a.Name, v.VaccineName, COALESCE(v.NextDueDate, 'не указана')
                FROM Vaccinations v
                JOIN Animals a ON a.Id = v.AnimalId
                ORDER BY COALESCE(v.NextDueDate, v.VaccinationDate);
                """,
            _ => """
                SELECT Name, Species || CASE WHEN Breed = '' THEN '' ELSE ', ' || Breed END, Status
                FROM Animals
                WHERE Status = 'В приюте'
                ORDER BY Species, Name;
                """
        };

        var rows = new List<ReportRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new ReportRow
            {
                Column1 = reader.GetString(0),
                Column2 = reader.GetString(1),
                Column3 = reader.GetString(2)
            });
        }

        return rows;
    }

    private void Initialize()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Animals (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Species TEXT NOT NULL,
                Breed TEXT NOT NULL DEFAULT '',
                Sex TEXT NOT NULL DEFAULT '',
                BirthDate TEXT NULL,
                ArrivalDate TEXT NOT NULL,
                Status TEXT NOT NULL,
                PhotoPath TEXT NULL,
                Notes TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Owners (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Phone TEXT NOT NULL DEFAULT '',
                Email TEXT NOT NULL DEFAULT '',
                Address TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Veterinarians (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Phone TEXT NOT NULL DEFAULT '',
                Email TEXT NOT NULL DEFAULT '',
                Specialization TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Adoptions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AnimalId INTEGER NOT NULL,
                OwnerId INTEGER NOT NULL,
                AdoptionDate TEXT NOT NULL,
                ReturnDate TEXT NULL,
                Notes TEXT NOT NULL DEFAULT '',
                FOREIGN KEY (AnimalId) REFERENCES Animals(Id) ON DELETE CASCADE,
                FOREIGN KEY (OwnerId) REFERENCES Owners(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Vaccinations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AnimalId INTEGER NOT NULL,
                VeterinarianId INTEGER NULL,
                VaccineName TEXT NOT NULL,
                VaccinationDate TEXT NOT NULL,
                NextDueDate TEXT NULL,
                Veterinarian TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT '',
                FOREIGN KEY (AnimalId) REFERENCES Animals(Id) ON DELETE CASCADE,
                FOREIGN KEY (VeterinarianId) REFERENCES Veterinarians(Id) ON DELETE SET NULL
            );
            """;
        command.ExecuteNonQuery();

        EnsureColumn(connection, "Vaccinations", "VeterinarianId", "INTEGER NULL");

        if (ExecuteInt(connection, "SELECT COUNT(*) FROM Veterinarians;") == 0)
        {
            SeedVeterinarians(connection);
        }

        if (ExecuteInt(connection, "SELECT COUNT(*) FROM Animals;") == 0)
        {
            Seed(connection);
        }

        BackfillVeterinarianIds(connection);
    }

    private static void SeedVeterinarians(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Veterinarians (FullName, Phone, Email, Specialization, Notes) VALUES
            ('Сидорук В.А.', '+375 33 000-00-01', 'orlova@example.com', 'Терапия и вакцинация', 'Ведёт плановые осмотры'),
            ('Прокудин А.А.', '+375 33 000-00-02', 'smirnov@example.com', 'Хирургия', 'Послеоперационное наблюдение');
            """;
        command.ExecuteNonQuery();
    }

    private static void Seed(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Owners (FullName, Phone, Email, Address, Notes) VALUES
            ('Иванов Иван Иванович', '+375 29 000-00-00', 'ivan@gmail.com', 'ул. Лесная, 12', 'Готов брать кошек на передержку'),
            ('Иванова Ольга васильевна', '+375 33 000-00-00', 'olga@gmail.com', 'пр. Мира, 8', 'Уже усыновляла животное');

            INSERT INTO Animals (Name, Species, Breed, Sex, BirthDate, ArrivalDate, Status, PhotoPath, Notes) VALUES
            ('Барсик', 'Кошка', 'Европейская', 'М', '2022-05-12', '2024-01-14', 'В приюте', NULL, 'Спокойный, хорошо ладит с людьми'),
            ('Молли', 'Собака', 'Метис', 'Ж', '2021-09-03', '2023-10-20', 'Усыновлён', NULL, 'Активная, любит прогулки'),
            ('Луна', 'Кошка', 'Сибирская', 'Ж', '2020-03-18', '2024-02-02', 'В приюте', NULL, 'Нужна регулярная вакцинация'),
            ('Ричи', 'Собака', 'Корги', 'М', '2019-11-27', '2023-12-05', 'На лечении', NULL, 'После операции, наблюдение ветеринара');

            INSERT INTO Adoptions (AnimalId, OwnerId, AdoptionDate, ReturnDate, Notes) VALUES
            (2, 2, '2024-04-15', NULL, 'Пробный период прошёл успешно');

            INSERT INTO Vaccinations (AnimalId, VeterinarianId, VaccineName, VaccinationDate, NextDueDate, Veterinarian, Notes) VALUES
            (1, (SELECT Id FROM Veterinarians WHERE FullName = 'Орлова Н.В.' LIMIT 1), 'Комплексная вакцина', '2024-03-10', '2025-03-10', 'Орлова Н.В.', ''),
            (3, (SELECT Id FROM Veterinarians WHERE FullName = 'Смирнов П.А.' LIMIT 1), 'Бешенство', '2023-12-02', '2024-12-02', 'Смирнов П.А.', 'Нужен повторный осмотр'),
            (4, (SELECT Id FROM Veterinarians WHERE FullName = 'Орлова Н.В.' LIMIT 1), 'Комплексная вакцина', '2024-01-21', '2025-01-21', 'Орлова Н.В.', '');
            """;
        command.ExecuteNonQuery();
    }

    private static void BackfillVeterinarianIds(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Vaccinations
            SET VeterinarianId = (
                SELECT Id
                FROM Veterinarians
                WHERE Veterinarians.FullName = Vaccinations.Veterinarian
                LIMIT 1
            )
            WHERE VeterinarianId IS NULL
              AND Veterinarian <> ''
              AND EXISTS (
                  SELECT 1
                  FROM Veterinarians
                  WHERE Veterinarians.FullName = Vaccinations.Veterinarian
              );
            """;
        command.ExecuteNonQuery();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void Add(SqliteCommand command, string name, object? value)
    {
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    }

    private static string? FormatDate(DateTime? date)
    {
        return date?.ToString("yyyy-MM-dd");
    }

    private static DateTime? ReadDate(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        return DateTime.TryParse(reader.GetString(ordinal), out var date) ? date : null;
    }

    private static int ExecuteInt(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void EnsureColumn(SqliteConnection connection, string tableName, string columnName, string columnDefinition)
    {
        using var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = $"PRAGMA table_info({tableName});";

        using (var reader = checkCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alterCommand.ExecuteNonQuery();
    }

    private static IReadOnlyList<ChartPoint> ReadChartPoints(SqliteCommand command)
    {
        var points = new List<ChartPoint>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            points.Add(new ChartPoint
            {
                Label = reader.GetString(0),
                Value = reader.GetInt32(1)
            });
        }

        return points;
    }
}
