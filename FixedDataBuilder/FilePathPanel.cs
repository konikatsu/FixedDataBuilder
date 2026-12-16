namespace FixedDataBuilder;

internal static class FilePathPanel
{
    public static TableLayoutPanel Create(int rows)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = rows,
            Padding = new Padding(8, 6, 8, 4)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        return panel;
    }

    public static Label LabelFor(string text) => new()
    {
        Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
    };

    public static void ConfigureTextBox(TextBox box)
    {
        box.Dock = DockStyle.Fill;
        box.ReadOnly = true;
        box.Margin = new Padding(0, 1, 0, 3);
    }

    public static void AddDataRow(TableLayoutPanel panel, int row, TextBox box, string buttonName, Action open)
        => AddFileRow(panel, row, box, "データファイル", buttonName, "データを開く...", open);

    public static void AddFileRow(TableLayoutPanel panel, int row, TextBox box, string label,
        string buttonName, string buttonText, Action open)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        ConfigureTextBox(box);
        box.AccessibleName = label;
        var button = new Button
        {
            Name = buttonName, Text = buttonText, Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 0, 0), UseVisualStyleBackColor = true
        };
        button.Click += (_, _) => open();
        panel.Controls.Add(LabelFor(label), 0, row);
        panel.Controls.Add(box, 1, row);
        panel.Controls.Add(button, 2, row);
    }

    public static OpenFileDialog DataDialog() => new()
    {
        Filter = "データファイル (*.dat;*.txt;*.csv)|*.dat;*.txt;*.csv|CSVデータ (*.csv)|*.csv|固定長データ (*.dat;*.txt)|*.dat;*.txt|すべてのファイル (*.*)|*.*",
        Title = "データファイルを選択"
    };
}
