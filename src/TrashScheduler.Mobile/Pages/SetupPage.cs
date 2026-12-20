using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile.Pages;

/// <summary>Area, reminders and colours. Nothing changes until "Zapisz" is pressed.</summary>
public sealed class SetupPage : ContentPage
{
    private const int MaxSuggestions = 5;

    private readonly VerticalStackLayout _body = new() { Padding = 16, Spacing = 10 };
    private readonly Picker _area = new() { Title = "Rejon", ItemDisplayBinding = Binding.Create(static (Area a) => a.Name) };
    private readonly Label _streets = new() { FontSize = 12, MaxLines = 4, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Entry _street = new() { Placeholder = "Ulica" };
    private readonly VerticalStackLayout _suggestions = new() { Spacing = 2 };
    private readonly Entry _number = new() { Placeholder = "Numer domu, np. 24a" };
    private readonly Label _addressResult = new();
    private readonly Switch _enabled = new();
    private readonly Picker _day = new() { Title = "Kiedy", ItemsSource = new[] { "Dzień przed odbiorem", "W dniu odbioru" } };
    private readonly TimePicker _time = new() { Format = "HH:mm" };
    private readonly Dictionary<WasteType, CheckBox> _types = [];
    private readonly Dictionary<WasteType, Button> _swatches = [];

    private ScheduleData? _data;
    private AreaSelection? _selection;
    private Dictionary<WasteType, string> _colours = [];
    private bool _filling;

    public SetupPage()
    {
        Title = "Ustawienia";
        Content = new ScrollView { Content = _body };
        _area.SelectedIndexChanged += (_, _) => AreaPicked();
        _street.TextChanged += (_, _) => Suggest();
        _day.SelectedIndexChanged += (_, _) => DayPicked();
    }

    private static DateOnly Today => DateOnly.FromDateTime(RedaTime.ToLocal(DateTimeOffset.UtcNow));

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Coming back from the colour page must not undo what was already changed here
        if (_data is null)
            await Load();
    }

    private async Task Load()
    {
        _body.Clear();
        _body.Add(new Label { Text = "Pobieranie harmonogramu…" });
        _data = await Task.Run(async () =>
        {
            if (AppServices.Schedule.Load() is { } stored)
                return stored;
            await AppServices.UpdateAsync("setup");
            return AppServices.Schedule.Load();
        });

        _body.Clear();
        if (_data is not null)
        {
            Build();
            Fill(_data, AppServices.Settings.Read());
            return;
        }

        _body.Add(new Label { Text = "Nie udało się pobrać harmonogramu. Sprawdź połączenie z internetem." });
        _body.Add(Button("Spróbuj ponownie", Load));
    }

    private void Build()
    {
        Add(Heading("Rejon"), _area, _streets, Heading("albo znajdź po adresie"), _street, _suggestions, _number, Button("Znajdź rejon", FindArea), _addressResult);
        Add(Heading("Przypomnienia"), new HorizontalStackLayout { Spacing = 10, Children = { _enabled, Middle("Włączone") } }, _day, _time);
        Add(Heading("Rodzaje odpadów i kolory"));
        foreach (var type in Enum.GetValues<WasteType>())
        {
            var swatch = new Button { WidthRequest = 44, HeightRequest = 44, BorderWidth = 1, BorderColor = Colors.Gray };
            SemanticProperties.SetDescription(swatch, $"Kolor: {PolishText.Name(type)}");
            swatch.Clicked += async (_, _) =>
                await Navigation.PushModalAsync(new ColourPage(PolishText.Name(type), _colours[type], colour => SetColour(type, colour)));
            (_swatches[type], _types[type]) = (swatch, new CheckBox());
            Add(new HorizontalStackLayout { Spacing = 10, Children = { _types[type], swatch, Middle(PolishText.Name(type)) } });
        }

        Add(Button("Przywróć kolory z kalendarza", () =>
        {
            foreach (var (type, colour) in WasteColours.Default)
                SetColour(type, colour);
            return Task.CompletedTask;
        }));
        Add(Button("Zapisz", Save));
        Add(Heading("Telefon"), new Label { Text = "Zgody potrzebne do przypomnień, test i diagnostyka." }, Button("Telefon i diagnostyka", () => Shell.Current.GoToAsync("phone")));
        Add(Heading("Strona miasta"), new Label { Text = "Powiadomienia o zmianach harmonogramu na stronie miasta." }, Button("Sprawdzanie strony", () => Shell.Current.GoToAsync("website")));
    }

    private void Fill(ScheduleData data, AppSettings settings)
    {
        _filling = true;
        _selection = settings.Area;
        _area.ItemsSource = data.Areas.ToList();
        _area.SelectedItem = data.Areas.FirstOrDefault(a => a.Id == _selection?.AreaId);
        _street.Text = _selection?.Street ?? "";
        _number.Text = _selection?.Number?.ToString() ?? "";
        _enabled.IsToggled = settings.Reminders.Enabled;
        _day.SelectedIndex = (int)settings.Reminders.Day;
        _time.Time = settings.Reminders.Time.ToTimeSpan();
        foreach (var type in Enum.GetValues<WasteType>())
        {
            _types[type].IsChecked = settings.Reminders.Types.Contains(type);
            SetColour(type, WasteColours.Of(settings.Colours, type));
        }

        _filling = false;
        ShowArea();
    }

    private void AreaPicked()
    {
        if (_filling || _area.SelectedItem is not Area area)
            return;
        _selection = new AreaSelection(area.Id);

        // An address left on the screen would look as if it were still used
        _filling = true;
        _street.Text = _number.Text = _addressResult.Text = "";
        _filling = false;
        _suggestions.Clear();
        ShowArea();
    }

    private void ShowArea()
    {
        if (_data is null || _area.SelectedItem is not Area area)
            return;
        _streets.Text = Setup.StreetHint(_data, area.Id, Today);

        // Multi-family buildings have no ash collection
        _types[WasteType.Ashes].IsEnabled = area.Housing == Housing.Single;
    }

    private void Suggest()
    {
        _suggestions.Clear();
        if (_filling || _data is null)
            return;
        foreach (var name in Setup.FindStreets(_data, _street.Text, MaxSuggestions))
        {
            _suggestions.Add(Button(name, () =>
            {
                _filling = true;
                _street.Text = name;
                _filling = false;
                _suggestions.Clear();
                // The tapped suggestion has just been removed, which would take the focus away again
                Dispatcher.Dispatch(() => _number.Focus());
                return Task.CompletedTask;
            }));
        }
    }

    private Task FindArea()
    {
        _suggestions.Clear();
        var numberText = _number.Text?.Trim() ?? "";
        HouseNumber? number = HouseNumber.TryParse(numberText, out var parsed) ? parsed : null;
        var street = _data!.Streets.FirstOrDefault(s => string.Equals(s.Name, _street.Text?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (street is null)
        {
            _addressResult.Text = "Wybierz ulicę z podpowiedzi.";
        }
        else if (number is null)
        {
            _addressResult.Text = numberText.Length == 0 ? "Podaj numer domu." : "Nieprawidłowy numer domu.";
        }
        else if (AddressLookup.FindArea(_data, street.Name, number, Today) is not { } found)
        {
            _addressResult.Text = "Brak wyników. Wybierz rejon z listy.";
        }
        else
        {
            _filling = true;
            _area.SelectedItem = _data.Areas.First(a => a.Id == found);
            _filling = false;
            _selection = new AreaSelection(found, street.Name, number);
            _addressResult.Text = $"{street.Name} {number}: {_data.Areas.First(a => a.Id == found).Name}";
            ShowArea();
        }

        return Task.CompletedTask;
    }

    private void DayPicked()
    {
        if (_filling)
            return;

        // Each option allows different hours, so start from one that is allowed
        var day = (ReminderDay)_day.SelectedIndex;
        if (!ReminderSettings.IsTimeAllowed(day, ChosenTime()))
            _time.Time = day == ReminderDay.DayBefore ? ReminderSettings.Default.Time.ToTimeSpan() : new TimeSpan(5, 30, 0);
    }

    private TimeOnly ChosenTime() => TimeOnly.FromTimeSpan(_time.Time ?? TimeSpan.Zero);

    private void SetColour(WasteType type, string colour)
    {
        _colours[type] = colour;
        _swatches[type].BackgroundColor = Color.FromArgb(colour);
    }

    private async Task Save()
    {
        var types = _types.Where(t => t.Value.IsChecked).Select(t => t.Key).ToHashSet();
        var reminders = new ReminderSettings(_enabled.IsToggled, (ReminderDay)_day.SelectedIndex, ChosenTime(), types);
        if (Setup.Problem(_selection, reminders) is { } problem)
        {
            await DisplayAlertAsync("Nie zapisano", problem, "OK");
            return;
        }

        var settings = AppServices.Settings.Read() with { Area = _selection, Reminders = reminders, Colours = new Dictionary<WasteType, string>(_colours) };
        await Task.Run(() => AppServices.Save(settings));
        await Shell.Current.GoToAsync(Phone.Checks().Any(c => !c.Ok) ? "../phone" : "..");
    }

    private void Add(params IView[] views)
    {
        foreach (var view in views)
            _body.Add(view);
    }

    private static Label Heading(string text) => new() { Text = text, FontSize = 18, FontAttributes = FontAttributes.Bold };

    private static Label Middle(string text) => new() { Text = text, VerticalOptions = LayoutOptions.Center };

    private static Button Button(string text, Func<Task> action)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) => await action();
        return button;
    }
}
