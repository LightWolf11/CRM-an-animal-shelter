using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AnimalShelterManager.Data;
using AnimalShelterManager.Models;
using Microsoft.Win32;

namespace AnimalShelterManager;

public partial class MainWindow : Window
{
    private ShelterRepository? _repository;
    private ObservableCollection<Animal> _animals = new();
    private ObservableCollection<Owner> _owners = new();
    private ObservableCollection<Veterinarian> _veterinarians = new();
    private ObservableCollection<AdoptionRecord> _adoptions = new();
    private ObservableCollection<VaccinationRecord> _vaccinations = new();
    private ObservableCollection<Animal> _animalLookup = new();
    private ObservableCollection<Owner> _ownerLookup = new();
    private ObservableCollection<Veterinarian> _veterinarianLookup = new();

    private Animal? _selectedAnimal;
    private Owner? _selectedOwner;
    private Veterinarian? _selectedVeterinarian;
    private AdoptionRecord? _selectedAdoption;
    private VaccinationRecord? _selectedVaccination;
    private string? _animalPhotoPath;

    public MainWindow()
    {
        InitializeComponent();

        if (IsInDesigner)
        {
            ApplyDesignPreview();
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (IsInDesigner)
        {
            return;
        }

        _repository ??= new ShelterRepository();
        LoadAll();
        ClearAnimalForm();
        ClearOwnerForm();
        ClearVeterinarianForm();
        ClearAdoptionForm();
        ClearVaccinationForm();
        StatusText.Text = "Готово к работе";
    }

    private bool IsInDesigner => DesignerProperties.GetIsInDesignMode(this);

    private ShelterRepository Repository =>
        _repository ?? throw new InvalidOperationException("Repository is available only at runtime.");

    private void RefreshAll_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        LoadAll();
        StatusText.Text = "Данные обновлены";
    }

    private void LoadAll()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        LoadSpeciesFilter();
        LoadAnimals();
        LoadOwners();
        LoadVeterinarians();
        RefreshLookupLists();
        LoadAdoptions();
        LoadVaccinations();
        LoadReport();
        LoadStatistics();
    }

    private bool EnsureRuntime()
    {
        if (IsInDesigner)
        {
            return false;
        }

        _repository ??= new ShelterRepository();
        return true;
    }

    private void ApplyDesignPreview()
    {
        _animals = new ObservableCollection<Animal>
        {
            new() { Name = "Барсик", Species = "Кошка", Breed = "Европейская", Sex = "М", Status = "В приюте", CurrentOwner = "" },
            new() { Name = "Молли", Species = "Собака", Breed = "Метис", Sex = "Ж", Status = "Усыновлён", CurrentOwnerId = 2, CurrentOwner = "Илья Морозов" },
            new() { Name = "Луна", Species = "Кошка", Breed = "Сибирская", Sex = "Ж", Status = "На лечении", CurrentOwner = "" }
        };
        AnimalsGrid.ItemsSource = _animals;

        _owners = new ObservableCollection<Owner>
        {
            new() { FullName = "Анна Кузнецова", Phone = "+7 900 111-22-33", Email = "anna@example.com", Address = "ул. Лесная, 12", ActiveAdoptions = 0 },
            new() { FullName = "Илья Морозов", Phone = "+7 901 555-13-77", Email = "ilya@example.com", Address = "пр. Мира, 8", ActiveAdoptions = 1 }
        };
        OwnersGrid.ItemsSource = _owners;

        _veterinarians = new ObservableCollection<Veterinarian>
        {
            new() { Id = 1, FullName = "Орлова Н.В.", Phone = "+7 902 100-45-11", Email = "orlova@example.com", Specialization = "Терапия и вакцинация", PlannedVaccinations = 2 },
            new() { Id = 2, FullName = "Смирнов П.А.", Phone = "+7 903 220-18-44", Email = "smirnov@example.com", Specialization = "Хирургия", PlannedVaccinations = 1 }
        };
        VeterinariansGrid.ItemsSource = _veterinarians;

        _animalLookup = new ObservableCollection<Animal>(_animals);
        _ownerLookup = new ObservableCollection<Owner>(_owners);
        _veterinarianLookup = new ObservableCollection<Veterinarian>(_veterinarians);
        AnimalOwnerBox.ItemsSource = _ownerLookup;
        AdoptionAnimalBox.ItemsSource = _animalLookup;
        AdoptionOwnerBox.ItemsSource = _ownerLookup;
        VaccinationAnimalBox.ItemsSource = _animalLookup;
        VaccinationVeterinarianBox.ItemsSource = _veterinarianLookup;

        _adoptions = new ObservableCollection<AdoptionRecord>
        {
            new() { AnimalName = "Молли", OwnerName = "Илья Морозов", AdoptionDate = DateTime.Today.AddDays(-12), Notes = "Пробный период прошёл успешно" }
        };
        AdoptionsGrid.ItemsSource = _adoptions;

        _vaccinations = new ObservableCollection<VaccinationRecord>
        {
            new() { AnimalName = "Барсик", VeterinarianId = 1, VaccineName = "Комплексная вакцина", VaccinationDate = DateTime.Today.AddMonths(-2), NextDueDate = DateTime.Today.AddMonths(10), Veterinarian = "Орлова Н.В." },
            new() { AnimalName = "Луна", VeterinarianId = 2, VaccineName = "Бешенство", VaccinationDate = DateTime.Today.AddMonths(-5), NextDueDate = DateTime.Today.AddMonths(7), Veterinarian = "Смирнов П.А." }
        };
        VaccinationsGrid.ItemsSource = _vaccinations;

        ReportColumn1.Header = "Животное";
        ReportColumn2.Header = "Вид и порода";
        ReportColumn3.Header = "Статус";
        ReportGrid.ItemsSource = new ObservableCollection<ReportRow>
        {
            new() { Column1 = "Барсик", Column2 = "Кошка, Европейская", Column3 = "В приюте" },
            new() { Column1 = "Луна", Column2 = "Кошка, Сибирская", Column3 = "На лечении" }
        };

        TotalAnimalsText.Text = "24";
        AvailableAnimalsText.Text = "15";
        AdoptedAnimalsText.Text = "7";
        OwnersCountText.Text = "18";
        OverdueVaccinationsText.Text = "2";

        RenderChart(SpeciesChartPanel, new List<ChartPoint>
        {
            new() { Label = "Кошки", Value = 12 },
            new() { Label = "Собаки", Value = 9 },
            new() { Label = "Птицы", Value = 3 }
        }, ResourceBrush("AccentBrush", Brushes.Teal));

        RenderChart(StatusChartPanel, new List<ChartPoint>
        {
            new() { Label = "В приюте", Value = 15 },
            new() { Label = "Усыновлены", Value = 7 },
            new() { Label = "На лечении", Value = 2 }
        }, ResourceBrush("WarmBrush", Brushes.Chocolate));

        StatusText.Text = "Режим дизайнера: показаны условные данные";
    }

    private void LoadAnimals()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _animals = new ObservableCollection<Animal>(Repository.GetAnimals(
            AnimalSearchBox?.Text,
            ComboText(SpeciesFilterBox),
            ComboText(StatusFilterBox)));

        AnimalsGrid.ItemsSource = _animals;
    }

    private void LoadSpeciesFilter()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (SpeciesFilterBox is null)
        {
            return;
        }

        var selected = ComboText(SpeciesFilterBox);
        SpeciesFilterBox.SelectionChanged -= AnimalFilters_Changed;
        SpeciesFilterBox.Items.Clear();
        SpeciesFilterBox.Items.Add(new ComboBoxItem { Content = "Все" });

        foreach (var species in Repository.GetSpecies())
        {
            SpeciesFilterBox.Items.Add(new ComboBoxItem { Content = species });
        }

        SelectComboItem(SpeciesFilterBox, string.IsNullOrWhiteSpace(selected) ? "Все" : selected);
        SpeciesFilterBox.SelectionChanged += AnimalFilters_Changed;
    }

    private void LoadOwners()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _owners = new ObservableCollection<Owner>(Repository.GetOwners(OwnerSearchBox?.Text));
        OwnersGrid.ItemsSource = _owners;
    }

    private void LoadVeterinarians()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _veterinarians = new ObservableCollection<Veterinarian>(Repository.GetVeterinarians(VeterinarianSearchBox?.Text));
        VeterinariansGrid.ItemsSource = _veterinarians;
    }

    private void RefreshLookupLists()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _animalLookup = new ObservableCollection<Animal>(Repository.GetAnimals());
        _ownerLookup = new ObservableCollection<Owner>(Repository.GetOwners());
        _veterinarianLookup = new ObservableCollection<Veterinarian>(Repository.GetVeterinarians());

        AnimalOwnerBox.ItemsSource = _ownerLookup;
        AdoptionAnimalBox.ItemsSource = _animalLookup;
        AdoptionOwnerBox.ItemsSource = _ownerLookup;
        VaccinationAnimalBox.ItemsSource = _animalLookup;
        VaccinationVeterinarianBox.ItemsSource = _veterinarianLookup;
    }

    private void LoadAdoptions()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _adoptions = new ObservableCollection<AdoptionRecord>(Repository.GetAdoptions());
        AdoptionsGrid.ItemsSource = _adoptions;
    }

    private void LoadVaccinations()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        _vaccinations = new ObservableCollection<VaccinationRecord>(Repository.GetVaccinations(VaccinationSearchBox?.Text));
        VaccinationsGrid.ItemsSource = _vaccinations;
    }

    private void AnimalFilters_Changed(object sender, EventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        LoadAnimals();
    }

    private void ResetAnimalFilters_Click(object sender, RoutedEventArgs e)
    {
        AnimalSearchBox.Text = string.Empty;
        SelectComboItem(SpeciesFilterBox, "Все");
        SelectComboItem(StatusFilterBox, "Все");
        LoadAnimals();
    }

    private void AnimalsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AnimalsGrid.SelectedItem is not Animal animal)
        {
            return;
        }

        _selectedAnimal = animal;
        AnimalNameBox.Text = animal.Name;
        SetComboText(AnimalSpeciesBox, animal.Species);
        AnimalBreedBox.Text = animal.Breed;
        SelectComboItem(AnimalSexBox, animal.Sex);
        AnimalBirthDatePicker.SelectedDate = animal.BirthDate;
        AnimalArrivalDatePicker.SelectedDate = animal.ArrivalDate;
        SelectComboItem(AnimalStatusBox, animal.Status);
        AnimalOwnerBox.SelectedValue = animal.CurrentOwnerId;
        UpdateAnimalOwnerPanel();
        AnimalNotesBox.Text = animal.Notes;
        SetAnimalPhoto(animal.PhotoPath);
    }

    private void AnimalStatusBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateAnimalOwnerPanel();
    }

    private void UpdateAnimalOwnerPanel()
    {
        if (AnimalOwnerPanel is null)
        {
            return;
        }

        var isAdopted = ComboText(AnimalStatusBox) == "Усыновлён";
        AnimalOwnerPanel.Visibility = isAdopted ? Visibility.Visible : Visibility.Collapsed;

        if (!isAdopted)
        {
            AnimalOwnerBox.SelectedIndex = -1;
        }
    }

    private void UploadPhoto_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Выберите фотографию животного",
            Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp|Все файлы|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var extension = Path.GetExtension(dialog.FileName);
        var targetPath = Path.Combine(Repository.PhotosDirectory, $"{Guid.NewGuid():N}{extension}");
        File.Copy(dialog.FileName, targetPath, overwrite: true);
        SetAnimalPhoto(targetPath);
        StatusText.Text = "Фото загружено";
    }

    private void SaveAnimal_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(AnimalNameBox.Text) || string.IsNullOrWhiteSpace(ComboText(AnimalSpeciesBox)))
        {
            ShowWarning("Заполните имя и вид животного.");
            return;
        }

        var animal = _selectedAnimal ?? new Animal();
        animal.Name = AnimalNameBox.Text.Trim();
        animal.Species = ComboText(AnimalSpeciesBox).Trim();
        animal.Breed = AnimalBreedBox.Text.Trim();
        animal.Sex = ComboText(AnimalSexBox);
        animal.BirthDate = AnimalBirthDatePicker.SelectedDate;
        animal.ArrivalDate = AnimalArrivalDatePicker.SelectedDate ?? DateTime.Today;
        animal.Status = ComboText(AnimalStatusBox);
        animal.PhotoPath = _animalPhotoPath;
        animal.Notes = AnimalNotesBox.Text.Trim();

        if (animal.Status == "Усыновлён" && AnimalOwnerBox.SelectedValue is not int)
        {
            ShowWarning("Для статуса «Усыновлён» выберите владельца.");
            return;
        }

        Repository.SaveAnimal(animal);

        if (animal.Status == "Усыновлён" && AnimalOwnerBox.SelectedValue is int selectedOwnerId)
        {
            Repository.AssignAnimalOwner(animal.Id, selectedOwnerId);
        }
        else
        {
            Repository.CloseActiveAdoption(animal.Id, animal.Status);
        }

        LoadSpeciesFilter();
        LoadAnimals();
        LoadOwners();
        RefreshLookupLists();
        LoadAdoptions();
        LoadStatistics();
        LoadReport();
        ClearAnimalForm();
        StatusText.Text = "Карточка животного сохранена";
    }

    private void NewAnimal_Click(object sender, RoutedEventArgs e)
    {
        ClearAnimalForm();
    }

    private void DeleteAnimal_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (_selectedAnimal is null)
        {
            ShowWarning("Выберите животное для удаления.");
            return;
        }

        if (!Confirm($"Удалить карточку: {_selectedAnimal.Name}?"))
        {
            return;
        }

        Repository.DeleteAnimal(_selectedAnimal.Id);
        LoadAll();
        ClearAnimalForm();
        StatusText.Text = "Карточка животного удалена";
    }

    private void ClearAnimalForm()
    {
        _selectedAnimal = null;
        AnimalsGrid.SelectedItem = null;
        AnimalNameBox.Text = string.Empty;
        SetComboText(AnimalSpeciesBox, string.Empty);
        AnimalBreedBox.Text = string.Empty;
        SelectComboItem(AnimalSexBox, "Не указан");
        AnimalBirthDatePicker.SelectedDate = null;
        AnimalArrivalDatePicker.SelectedDate = DateTime.Today;
        SelectComboItem(AnimalStatusBox, "В приюте");
        AnimalOwnerBox.SelectedIndex = -1;
        UpdateAnimalOwnerPanel();
        AnimalNotesBox.Text = string.Empty;
        SetAnimalPhoto(null);
    }

    private void SetAnimalPhoto(string? path)
    {
        _animalPhotoPath = path;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            AnimalPhotoImage.Source = null;
            return;
        }

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        AnimalPhotoImage.Source = bitmap;
    }

    private void OwnerSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
        {
            LoadOwners();
        }
    }

    private void OwnersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OwnersGrid.SelectedItem is not Owner owner)
        {
            return;
        }

        _selectedOwner = owner;
        OwnerNameBox.Text = owner.FullName;
        OwnerPhoneBox.Text = owner.Phone;
        OwnerEmailBox.Text = owner.Email;
        OwnerAddressBox.Text = owner.Address;
        OwnerNotesBox.Text = owner.Notes;
    }

    private void SaveOwner_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(OwnerNameBox.Text))
        {
            ShowWarning("Заполните ФИО владельца.");
            return;
        }

        var owner = _selectedOwner ?? new Owner();
        owner.FullName = OwnerNameBox.Text.Trim();
        owner.Phone = OwnerPhoneBox.Text.Trim();
        owner.Email = OwnerEmailBox.Text.Trim();
        owner.Address = OwnerAddressBox.Text.Trim();
        owner.Notes = OwnerNotesBox.Text.Trim();

        Repository.SaveOwner(owner);
        LoadOwners();
        RefreshLookupLists();
        LoadStatistics();
        LoadReport();
        ClearOwnerForm();
        StatusText.Text = "Карточка владельца сохранена";
    }

    private void NewOwner_Click(object sender, RoutedEventArgs e)
    {
        ClearOwnerForm();
    }

    private void DeleteOwner_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (_selectedOwner is null)
        {
            ShowWarning("Выберите владельца для удаления.");
            return;
        }

        if (!Confirm($"Удалить владельца: {_selectedOwner.FullName}?"))
        {
            return;
        }

        Repository.DeleteOwner(_selectedOwner.Id);
        LoadAll();
        ClearOwnerForm();
        StatusText.Text = "Карточка владельца удалена";
    }

    private void ClearOwnerForm()
    {
        _selectedOwner = null;
        OwnersGrid.SelectedItem = null;
        OwnerNameBox.Text = string.Empty;
        OwnerPhoneBox.Text = string.Empty;
        OwnerEmailBox.Text = string.Empty;
        OwnerAddressBox.Text = string.Empty;
        OwnerNotesBox.Text = string.Empty;
    }

    private void VeterinarianSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
        {
            LoadVeterinarians();
        }
    }

    private void VeterinariansGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VeterinariansGrid.SelectedItem is not Veterinarian veterinarian)
        {
            return;
        }

        _selectedVeterinarian = veterinarian;
        VeterinarianNameBox.Text = veterinarian.FullName;
        VeterinarianPhoneBox.Text = veterinarian.Phone;
        VeterinarianEmailBox.Text = veterinarian.Email;
        VeterinarianSpecializationBox.Text = veterinarian.Specialization;
        VeterinarianNotesBox.Text = veterinarian.Notes;
    }

    private void SaveVeterinarian_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(VeterinarianNameBox.Text))
        {
            ShowWarning("Заполните ФИО ветеринара.");
            return;
        }

        var veterinarian = _selectedVeterinarian ?? new Veterinarian();
        veterinarian.FullName = VeterinarianNameBox.Text.Trim();
        veterinarian.Phone = VeterinarianPhoneBox.Text.Trim();
        veterinarian.Email = VeterinarianEmailBox.Text.Trim();
        veterinarian.Specialization = VeterinarianSpecializationBox.Text.Trim();
        veterinarian.Notes = VeterinarianNotesBox.Text.Trim();

        Repository.SaveVeterinarian(veterinarian);
        LoadVeterinarians();
        RefreshLookupLists();
        LoadVaccinations();
        ClearVeterinarianForm();
        StatusText.Text = "Карточка ветеринара сохранена";
    }

    private void NewVeterinarian_Click(object sender, RoutedEventArgs e)
    {
        ClearVeterinarianForm();
    }

    private void DeleteVeterinarian_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (_selectedVeterinarian is null)
        {
            ShowWarning("Выберите ветеринара для удаления.");
            return;
        }

        if (!Confirm($"Удалить ветеринара: {_selectedVeterinarian.FullName}?"))
        {
            return;
        }

        Repository.DeleteVeterinarian(_selectedVeterinarian.Id);
        LoadVeterinarians();
        RefreshLookupLists();
        LoadVaccinations();
        ClearVeterinarianForm();
        StatusText.Text = "Карточка ветеринара удалена";
    }

    private void ClearVeterinarianForm()
    {
        _selectedVeterinarian = null;
        VeterinariansGrid.SelectedItem = null;
        VeterinarianNameBox.Text = string.Empty;
        VeterinarianPhoneBox.Text = string.Empty;
        VeterinarianEmailBox.Text = string.Empty;
        VeterinarianSpecializationBox.Text = string.Empty;
        VeterinarianNotesBox.Text = string.Empty;
    }

    private void AdoptionsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AdoptionsGrid.SelectedItem is not AdoptionRecord adoption)
        {
            return;
        }

        _selectedAdoption = adoption;
        AdoptionAnimalBox.SelectedValue = adoption.AnimalId;
        AdoptionOwnerBox.SelectedValue = adoption.OwnerId;
        AdoptionDatePicker.SelectedDate = adoption.AdoptionDate;
        ReturnDatePicker.SelectedDate = adoption.ReturnDate;
        AdoptionNotesBox.Text = adoption.Notes;
    }

    private void SaveAdoption_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (AdoptionAnimalBox.SelectedValue is not int animalId || AdoptionOwnerBox.SelectedValue is not int ownerId)
        {
            ShowWarning("Выберите животное и владельца.");
            return;
        }

        var adoption = _selectedAdoption ?? new AdoptionRecord();
        adoption.AnimalId = animalId;
        adoption.OwnerId = ownerId;
        adoption.AdoptionDate = AdoptionDatePicker.SelectedDate ?? DateTime.Today;
        adoption.ReturnDate = ReturnDatePicker.SelectedDate;
        adoption.Notes = AdoptionNotesBox.Text.Trim();

        Repository.SaveAdoption(adoption);
        LoadAll();
        ClearAdoptionForm();
        StatusText.Text = "История усыновления сохранена";
    }

    private void NewAdoption_Click(object sender, RoutedEventArgs e)
    {
        ClearAdoptionForm();
    }

    private void DeleteAdoption_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (_selectedAdoption is null)
        {
            ShowWarning("Выберите запись усыновления.");
            return;
        }

        if (!Confirm("Удалить выбранную запись усыновления?"))
        {
            return;
        }

        Repository.DeleteAdoption(_selectedAdoption.Id, _selectedAdoption.AnimalId);
        LoadAll();
        ClearAdoptionForm();
        StatusText.Text = "Запись усыновления удалена";
    }

    private void ClearAdoptionForm()
    {
        _selectedAdoption = null;
        AdoptionsGrid.SelectedItem = null;
        AdoptionAnimalBox.SelectedIndex = -1;
        AdoptionOwnerBox.SelectedIndex = -1;
        AdoptionDatePicker.SelectedDate = DateTime.Today;
        ReturnDatePicker.SelectedDate = null;
        AdoptionNotesBox.Text = string.Empty;
    }

    private void VaccinationSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
        {
            LoadVaccinations();
        }
    }

    private void VaccinationsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VaccinationsGrid.SelectedItem is not VaccinationRecord vaccination)
        {
            return;
        }

        _selectedVaccination = vaccination;
        VaccinationAnimalBox.SelectedValue = vaccination.AnimalId;
        VaccineNameBox.Text = vaccination.VaccineName;
        VaccinationDatePicker.SelectedDate = vaccination.VaccinationDate;
        NextDueDatePicker.SelectedDate = vaccination.NextDueDate;
        VaccinationVeterinarianBox.SelectedValue = vaccination.VeterinarianId;
        if (vaccination.VeterinarianId is null)
        {
            VaccinationVeterinarianBox.SelectedItem = _veterinarianLookup.FirstOrDefault(veterinarian =>
                string.Equals(veterinarian.FullName, vaccination.Veterinarian, StringComparison.OrdinalIgnoreCase));
        }
        VaccinationNotesBox.Text = vaccination.Notes;
    }

    private void SaveVaccination_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (VaccinationAnimalBox.SelectedValue is not int animalId
            || VaccinationVeterinarianBox.SelectedItem is not Veterinarian veterinarian
            || string.IsNullOrWhiteSpace(VaccineNameBox.Text))
        {
            ShowWarning("Выберите животное, ветеринара и укажите вакцину.");
            return;
        }

        var vaccination = _selectedVaccination ?? new VaccinationRecord();
        vaccination.AnimalId = animalId;
        vaccination.VeterinarianId = veterinarian.Id;
        vaccination.VaccineName = VaccineNameBox.Text.Trim();
        vaccination.VaccinationDate = VaccinationDatePicker.SelectedDate ?? DateTime.Today;
        vaccination.NextDueDate = NextDueDatePicker.SelectedDate;
        vaccination.Veterinarian = veterinarian.FullName;
        vaccination.Notes = VaccinationNotesBox.Text.Trim();

        Repository.SaveVaccination(vaccination);
        LoadVaccinations();
        LoadVeterinarians();
        LoadStatistics();
        LoadReport();
        ClearVaccinationForm();
        StatusText.Text = "Запись вакцинации сохранена";
    }

    private void NewVaccination_Click(object sender, RoutedEventArgs e)
    {
        ClearVaccinationForm();
    }

    private void DeleteVaccination_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureRuntime())
        {
            return;
        }

        if (_selectedVaccination is null)
        {
            ShowWarning("Выберите запись вакцинации.");
            return;
        }

        if (!Confirm("Удалить выбранную запись вакцинации?"))
        {
            return;
        }

        Repository.DeleteVaccination(_selectedVaccination.Id);
        LoadVaccinations();
        LoadVeterinarians();
        LoadStatistics();
        LoadReport();
        ClearVaccinationForm();
        StatusText.Text = "Запись вакцинации удалена";
    }

    private void ClearVaccinationForm()
    {
        _selectedVaccination = null;
        VaccinationsGrid.SelectedItem = null;
        VaccinationAnimalBox.SelectedIndex = -1;
        VaccineNameBox.Text = string.Empty;
        VaccinationDatePicker.SelectedDate = DateTime.Today;
        NextDueDatePicker.SelectedDate = null;
        VaccinationVeterinarianBox.SelectedIndex = -1;
        VaccinationNotesBox.Text = string.Empty;
    }

    private void GenerateReport_Click(object sender, RoutedEventArgs e)
    {
        LoadReport();
        StatusText.Text = "Отчёт сформирован";
    }

    private void ReportTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            LoadReport();
        }
    }

    private void LoadReport()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        var reportType = ComboText(ReportTypeBox);
        ReportGrid.ItemsSource = new ObservableCollection<ReportRow>(Repository.GetReportRows(reportType));

        switch (reportType)
        {
            case "История усыновления":
                ReportColumn1.Header = "Животное";
                ReportColumn2.Header = "Владелец";
                ReportColumn3.Header = "Период";
                break;
            case "Ближайшие вакцинации":
                ReportColumn1.Header = "Животное";
                ReportColumn2.Header = "Вакцина";
                ReportColumn3.Header = "Следующая дата";
                break;
            default:
                ReportColumn1.Header = "Животное";
                ReportColumn2.Header = "Вид и порода";
                ReportColumn3.Header = "Статус";
                break;
        }
    }

    private void LoadStatistics()
    {
        if (!EnsureRuntime())
        {
            return;
        }

        var stats = Repository.GetDashboardStats();
        TotalAnimalsText.Text = stats.TotalAnimals.ToString();
        AvailableAnimalsText.Text = stats.AvailableAnimals.ToString();
        AdoptedAnimalsText.Text = stats.AdoptedAnimals.ToString();
        OwnersCountText.Text = stats.Owners.ToString();
        OverdueVaccinationsText.Text = stats.OverdueVaccinations.ToString();

        RenderChart(SpeciesChartPanel, Repository.GetSpeciesStats(), ResourceBrush("AccentBrush", Brushes.Teal));
        RenderChart(StatusChartPanel, Repository.GetStatusStats(), ResourceBrush("WarmBrush", Brushes.Chocolate));
    }

    private Brush ResourceBrush(string key, Brush fallback)
    {
        return TryFindResource(key) as Brush ?? fallback;
    }

    private static void RenderChart(Panel panel, IReadOnlyList<ChartPoint> points, Brush brush)
    {
        panel.Children.Clear();

        if (points.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "Нет данных",
                Foreground = Brushes.Gray
            });
            return;
        }

        var maxValue = Math.Max(1, points.Max(point => point.Value));

        foreach (var point in points)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });

            var label = new TextBlock
            {
                Text = point.Label,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var barTrack = new Border
            {
                Height = 24,
                Background = new SolidColorBrush(Color.FromRgb(231, 238, 240)),
                CornerRadius = new CornerRadius(5),
                VerticalAlignment = VerticalAlignment.Center
            };

            var bar = new Border
            {
                Width = Math.Max(10, 260.0 * point.Value / maxValue),
                Background = brush,
                CornerRadius = new CornerRadius(5),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            barTrack.Child = bar;

            var value = new TextBlock
            {
                Text = point.Value.ToString(),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };

            Grid.SetColumn(label, 0);
            Grid.SetColumn(barTrack, 1);
            Grid.SetColumn(value, 2);

            row.Children.Add(label);
            row.Children.Add(barTrack);
            row.Children.Add(value);
            panel.Children.Add(row);
        }
    }

    private static string ComboText(ComboBox comboBox)
    {
        return comboBox.SelectedItem switch
        {
            ComboBoxItem item => item.Content?.ToString() ?? string.Empty,
            string text => text,
            null => comboBox.Text ?? string.Empty,
            _ => comboBox.Text ?? comboBox.SelectedItem.ToString() ?? string.Empty
        };
    }

    private static void SetComboText(ComboBox comboBox, string text)
    {
        if (SelectComboItem(comboBox, text))
        {
            return;
        }

        comboBox.Text = text;
    }

    private static bool SelectComboItem(ComboBox comboBox, string text)
    {
        foreach (var item in comboBox.Items)
        {
            var itemText = item is ComboBoxItem comboBoxItem
                ? comboBoxItem.Content?.ToString()
                : item?.ToString();

            if (string.Equals(itemText, text, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = item;
                return true;
            }
        }

        comboBox.SelectedIndex = -1;
        return false;
    }

    private static bool Confirm(string text)
    {
        return MessageBox.Show(text, "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    private static void ShowWarning(string text)
    {
        MessageBox.Show(text, "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
