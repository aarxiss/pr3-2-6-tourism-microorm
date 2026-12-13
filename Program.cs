using System.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace TourismMicroOrm;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    private readonly string _databasePath = Path.Combine(AppContext.BaseDirectory, "tourism.db");
    private readonly DataGridView _grid = new();
    private readonly TextBox _name = new();
    private readonly TextBox _email = new();
    private readonly TextBox _phone = new();
    private readonly NumericUpDown _maxPrice = new();
    private readonly Label _status = new();
    private readonly Panel _clientEditor = new();
    private long? _selectedClientId;
    private bool _loading;
    private string _currentView = "clients";

    public MainForm()
    {
        Text = "ПР 3.2 (6) — MicroORM Dapper та SQLite";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(940, 620);
        Size = new Size(1200, 770);
        Font = new Font("Segoe UI", 10F);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(14) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = "Туристична агенція — робота з БД через MicroORM Dapper",
            AutoSize = true,
            Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            Padding = new Padding(0, 0, 0, 9)
        };
        root.Controls.Add(title, 0, 0);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 4, 0, 4) };
        toolbar.Controls.Add(MakeButton("Клієнти (CRUD)", (_, _) => LoadClients()));
        toolbar.Controls.Add(MakeButton("Тури (JOIN)", (_, _) => LoadJoinedTours()));
        toolbar.Controls.Add(new Label { Text = "Макс. ціна:", AutoSize = true, Margin = new Padding(10, 11, 2, 0) });
        _maxPrice.Minimum = 0;
        _maxPrice.Maximum = 1000000;
        _maxPrice.Increment = 500;
        _maxPrice.Value = 10000;
        _maxPrice.Width = 110;
        toolbar.Controls.Add(_maxPrice);
        toolbar.Controls.Add(MakeButton("Фільтр турів", (_, _) => LoadFilteredTours()));
        toolbar.Controls.Add(MakeButton("Агрегати бронювань", (_, _) => LoadBookingStats()));
        root.Controls.Add(toolbar, 0, 1);

        _clientEditor.Dock = DockStyle.Fill;
        _clientEditor.Padding = new Padding(0, 3, 0, 3);
        _clientEditor.Controls.Add(new Label { Text = "ПІБ", AutoSize = true, Location = new Point(0, 10) });
        _name.SetBounds(48, 6, 235, 30);
        _clientEditor.Controls.Add(_name);
        _clientEditor.Controls.Add(new Label { Text = "Email", AutoSize = true, Location = new Point(300, 10) });
        _email.SetBounds(355, 6, 250, 30);
        _clientEditor.Controls.Add(_email);
        _clientEditor.Controls.Add(new Label { Text = "Телефон", AutoSize = true, Location = new Point(620, 10) });
        _phone.SetBounds(695, 6, 165, 30);
        _clientEditor.Controls.Add(_phone);
        var actions = new FlowLayoutPanel { Location = new Point(0, 49), Size = new Size(900, 40), WrapContents = false };
        actions.Controls.Add(MakeButton("Додати", AddClient));
        actions.Controls.Add(MakeButton("Зберегти зміни", UpdateClient));
        actions.Controls.Add(MakeButton("Видалити вибраного", DeleteClient));
        actions.Controls.Add(MakeButton("Очистити форму", (_, _) => ClearEditor()));
        _clientEditor.Controls.Add(actions);
        root.Controls.Add(_clientEditor, 0, 2);

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.RowHeadersVisible = false;
        _grid.BackgroundColor = Color.White;
        _grid.SelectionChanged += GridSelectionChanged;
        root.Controls.Add(_grid, 0, 3);

        _status.AutoSize = true;
        _status.Padding = new Padding(0, 8, 0, 0);
        root.Controls.Add(_status, 0, 4);
        Controls.Add(root);

        LoadClients();
    }

    private static Button MakeButton(string text, EventHandler handler)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 34, Margin = new Padding(3, 3, 7, 3), Padding = new Padding(8, 0, 8, 0) };
        button.Click += handler;
        return button;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            ForeignKeys = true,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }

    private static DataTable ToTable<T>(IEnumerable<T> rows, params (string Property, string Caption)[] columns)
    {
        var table = new DataTable();
        var properties = typeof(T).GetProperties();
        foreach (var column in columns)
        {
            var property = properties.Single(p => p.Name == column.Property);
            table.Columns.Add(column.Caption, Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType);
        }
        foreach (var row in rows)
        {
            var values = columns.Select(column => properties.Single(p => p.Name == column.Property).GetValue(row) ?? DBNull.Value).ToArray();
            table.Rows.Add(values);
        }
        return table;
    }

    private void ShowQuery<T>(string sql, object? parameters, Func<IEnumerable<T>, DataTable> convert, string view)
    {
        try
        {
            using var connection = OpenConnection();
            var rows = connection.Query<T>(sql, parameters).AsList();
            _loading = true;
            _grid.DataSource = convert(rows);
            _loading = false;
            _currentView = view;
            _clientEditor.Visible = view == "clients";
            ClearEditor();
            _status.Text = $"Dapper Query<T> | Підключення активне | Рядків: {rows.Count} | База: tourism.db";
        }
        catch (Exception ex)
        {
            _loading = false;
            _status.Text = "Помилка виконання запиту через Dapper.";
            MessageBox.Show(this, ex.Message, "Помилка бази даних", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadClients() => ShowQuery<ClientRow>(
        "SELECT client_id AS ClientId, full_name AS FullName, email AS Email, phone AS Phone FROM clients ORDER BY client_id;",
        null,
        rows => ToTable(rows, (nameof(ClientRow.ClientId), "ID"), (nameof(ClientRow.FullName), "ПІБ"), (nameof(ClientRow.Email), "Email"), (nameof(ClientRow.Phone), "Телефон")),
        "clients");

    private void LoadJoinedTours() => ShowQuery<JoinedTourRow>(
        "SELECT t.tour_id AS TourId, t.tour_name AS TourName, c.country_name AS CountryName, h.city AS City, h.hotel_name AS HotelName, t.start_date AS StartDate, t.price_per_person AS PricePerPerson FROM tours t JOIN hotels h ON h.hotel_id=t.hotel_id JOIN countries c ON c.country_id=h.country_id ORDER BY t.start_date;",
        null,
        rows => ToTable(rows, (nameof(JoinedTourRow.TourId), "ID"), (nameof(JoinedTourRow.TourName), "Тур"), (nameof(JoinedTourRow.CountryName), "Країна"), (nameof(JoinedTourRow.City), "Місто"), (nameof(JoinedTourRow.HotelName), "Готель"), (nameof(JoinedTourRow.StartDate), "Початок"), (nameof(JoinedTourRow.PricePerPerson), "Ціна")),
        "join");

    private void LoadFilteredTours() => ShowQuery<FilteredTourRow>(
        "SELECT t.tour_id AS TourId, t.tour_name AS TourName, c.country_name AS CountryName, t.start_date AS StartDate, t.price_per_person AS PricePerPerson FROM tours t JOIN hotels h ON h.hotel_id=t.hotel_id JOIN countries c ON c.country_id=h.country_id WHERE t.price_per_person <= @MaxPrice ORDER BY t.price_per_person, t.start_date;",
        new { MaxPrice = (decimal)_maxPrice.Value },
        rows => ToTable(rows, (nameof(FilteredTourRow.TourId), "ID"), (nameof(FilteredTourRow.TourName), "Тур"), (nameof(FilteredTourRow.CountryName), "Країна"), (nameof(FilteredTourRow.StartDate), "Початок"), (nameof(FilteredTourRow.PricePerPerson), "Ціна")),
        "filter");

    private void LoadBookingStats() => ShowQuery<BookingStatsRow>(
        "SELECT t.tour_name AS TourName, COUNT(DISTINCT b.booking_id) AS BookingsCount, COALESCE(SUM(p.amount), 0) AS PaidTotal FROM tours t LEFT JOIN bookings b ON b.tour_id=t.tour_id LEFT JOIN payments p ON p.booking_id=b.booking_id GROUP BY t.tour_id, t.tour_name ORDER BY PaidTotal DESC, t.tour_name;",
        null,
        rows => ToTable(rows, (nameof(BookingStatsRow.TourName), "Тур"), (nameof(BookingStatsRow.BookingsCount), "Бронювань"), (nameof(BookingStatsRow.PaidTotal), "Сплачено")),
        "aggregate");

    private void GridSelectionChanged(object? sender, EventArgs e)
    {
        if (_loading || _currentView != "clients" || _grid.CurrentRow?.DataBoundItem is not DataRowView row)
            return;
        _selectedClientId = Convert.ToInt64(row["ID"]);
        _name.Text = Convert.ToString(row["ПІБ"]) ?? "";
        _email.Text = Convert.ToString(row["Email"]) ?? "";
        _phone.Text = Convert.ToString(row["Телефон"]) ?? "";
    }

    private bool ValidateClient()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrWhiteSpace(_phone.Text))
        {
            _status.Text = "Заповніть ПІБ, email і телефон.";
            return false;
        }
        if (!_email.Text.Contains('@'))
        {
            _status.Text = "Перевірте формат email.";
            return false;
        }
        return true;
    }

    private void AddClient(object? sender, EventArgs e)
    {
        if (!ValidateClient()) return;
        ExecuteClientChange("INSERT INTO clients(full_name,email,phone) VALUES(@Name,@Email,@Phone);", "Клієнта додано.");
    }

    private void UpdateClient(object? sender, EventArgs e)
    {
        if (_selectedClientId is null) { _status.Text = "Виберіть клієнта у таблиці."; return; }
        if (!ValidateClient()) return;
        ExecuteClientChange("UPDATE clients SET full_name=@Name,email=@Email,phone=@Phone WHERE client_id=@Id;", "Дані клієнта оновлено.", includeId: true);
    }

    private void ExecuteClientChange(string sql, string success, bool includeId = false)
    {
        try
        {
            using var connection = OpenConnection();
            var changed = connection.Execute(sql, new
            {
                Name = _name.Text.Trim(),
                Email = _email.Text.Trim(),
                Phone = _phone.Text.Trim(),
                Id = _selectedClientId
            });
            _status.Text = changed == 1 ? success : "Запис не змінено: перевірте вибраний ID.";
            LoadClients();
            _status.Text = $"Dapper Execute | {success}";
        }
        catch (Exception ex)
        {
            _status.Text = "Операцію не виконано.";
            MessageBox.Show(this, ex.Message, "Помилка бази даних", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DeleteClient(object? sender, EventArgs e)
    {
        if (_selectedClientId is null) { _status.Text = "Виберіть клієнта у таблиці."; return; }
        if (MessageBox.Show(this, $"Видалити клієнта ID {_selectedClientId}?", "Підтвердження видалення", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        try
        {
            using var connection = OpenConnection();
            var changed = connection.Execute("DELETE FROM clients WHERE client_id=@Id;", new { Id = _selectedClientId.Value });
            LoadClients();
            _status.Text = changed == 1 ? "Dapper Execute | Клієнта видалено." : "Запис не знайдено.";
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            _status.Text = "Видалення заборонене зовнішнім ключем.";
            MessageBox.Show(this, "Клієнта вже використано у бронюванні. Зовнішній ключ RESTRICT захистив пов’язані дані.", "Обмеження зв’язку", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Операцію не виконано.";
            MessageBox.Show(this, ex.Message, "Помилка бази даних", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ClearEditor()
    {
        if (_currentView != "clients") return;
        _selectedClientId = null;
        _name.Clear();
        _email.Clear();
        _phone.Clear();
    }
}

internal sealed class ClientRow
{
    public long ClientId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
}

internal sealed class JoinedTourRow
{
    public long TourId { get; set; }
    public string TourName { get; set; } = "";
    public string CountryName { get; set; } = "";
    public string City { get; set; } = "";
    public string HotelName { get; set; } = "";
    public string StartDate { get; set; } = "";
    public decimal PricePerPerson { get; set; }
}

internal sealed class FilteredTourRow
{
    public long TourId { get; set; }
    public string TourName { get; set; } = "";
    public string CountryName { get; set; } = "";
    public string StartDate { get; set; } = "";
    public decimal PricePerPerson { get; set; }
}

internal sealed class BookingStatsRow
{
    public string TourName { get; set; } = "";
    public long BookingsCount { get; set; }
    public decimal PaidTotal { get; set; }
}

