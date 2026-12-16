namespace FixedDataBuilder;

public sealed partial class MultiRecordViewForm : Form
{
    private sealed record ViewRow(string Label, string Kind, IReadOnlyList<string> Values, string? Warning = null,
        IReadOnlyList<FieldDefinition>? Fields = null, IReadOnlyDictionary<int, string>? FieldWarnings = null, int? RecordNo = null,
        string? Details = null, int FieldOffset = 0, string? KindText = null, bool GroupStart = false);
    private readonly TextBox definitionPath = new() { Name = "MultiDefinitionPath", Dock = DockStyle.Fill };
    private readonly TextBox dataPath = new() { Name = "MultiDataPath", Dock = DockStyle.Fill };
    private readonly NumericUpDown kindPosition = new() { Name = "MultiKindPosition", Minimum = 1, Maximum = 1000000, Value = 4, Width = 75 };
    private readonly ComboBox textEncoding = new() { Name = "MultiTextEncoding", DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly ComboBox nationalEncoding = new() { Name = "MultiNationalEncoding", DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
    private readonly ComboBox definitionEncoding = new() { Name = "MultiDefinitionEncoding", DropDownStyle = ComboBoxStyle.DropDownList, Width = 165 };
    private readonly ComboBox separator = new() { Name = "MultiSeparator", DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
    private readonly ComboBox commentMode = new() { Name = "MultiCommentMode", DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly ComboBox headingMode = new() { Name = "MultiHeadingMode", DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly CheckBox indentBody = new() { Name = "MultiIndentBody", Text = "明細を1列右に表示", Checked = true, AutoSize = true, Margin = new Padding(8, 7, 3, 0) };
    private readonly Button load = new() { Name = "LoadMultiRecords", Text = "読み込む", AutoSize = true };
    private readonly Button copyImage = new() { Name = "MultiCopyImage", Text = "全範囲を画像コピー", AutoSize = true, Enabled = false };
    private readonly Button saveImages = new() { Name = "MultiSaveImages", Text = "全範囲を画像保存...", AutoSize = true, Enabled = false };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Text = "定義CSVとデータファイルを指定してください。" };
    private readonly TextBox selectedComment = new() { Name = "MultiSelectedComment", Dock = DockStyle.Fill, ReadOnly = true,
        Multiline = true, ScrollBars = ScrollBars.Vertical, PlaceholderText = "項目を選ぶと備考を表示します。" };
    private readonly DataGridView grid = new()
    {
        Name = "MultiRecordGrid", Dock = DockStyle.Fill, ReadOnly = true, VirtualMode = true,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToOrderColumns = false,
        RowHeadersVisible = false, ColumnHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, SelectionMode = DataGridViewSelectionMode.CellSelect,
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText, ScrollBars = ScrollBars.Both
    };
    private IReadOnlyList<ViewRow> rows = [];
    private MultiRecordDefinition? loadedDefinition;
    private MultiRecordReadResult? loadedData;
    private string loadedDefinitionPath = "", loadedDataPath = "", loadedFormat = "";
    private int[]? fieldColumnWidths;
    private int[]? alignedWidths;
    private int[]? indentedWidths;
    private readonly Font dataFont;
    private readonly Font commentFont;

    public MultiRecordViewForm(Font? font = null)
    {
        Text = $"ヘッダー・明細表示（確認用） - FixedDataBuilder v{typeof(MainForm).Assembly.GetName().Version?.ToString(3)}"; StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1400, 850); MinimumSize = new Size(800, 500);
        dataFont = font is null ? new Font("MS Gothic", 10f) : (Font)font.Clone();
        commentFont = CommentDisplayStyle.CreateFont(dataFont);
        grid.Font = dataFont; grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
        textEncoding.Items.AddRange(JapaneseEncodings.TextNames.Cast<object>().ToArray()); textEncoding.SelectedIndex = 0;
        nationalEncoding.Items.AddRange(["MS932", "UTF-16LE", "UTF-32LE", "SJIS"]); nationalEncoding.SelectedIndex = 0;
        definitionEncoding.Items.AddRange(DefinitionFileText.Names.Cast<object>().ToArray()); definitionEncoding.SelectedIndex = 0;
        separator.Items.AddRange(["改行あり (CRLF/LF)", "改行なし"]); separator.SelectedIndex = 0;
        commentMode.Items.AddRange(["まとまりごと", "毎行", "最初のみ", "非表示"]); commentMode.SelectedIndex = 2;
        headingMode.Items.AddRange(["まとまりごと", "毎行", "最初のみ", "非表示"]); headingMode.SelectedIndex = 0;
        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(8) };
        main.RowStyles.Add(new(SizeType.AutoSize)); main.RowStyles.Add(new(SizeType.AutoSize)); main.RowStyles.Add(new(SizeType.AutoSize));
        main.RowStyles.Add(new(SizeType.Percent, 100)); main.RowStyles.Add(new(SizeType.Absolute, 80)); main.RowStyles.Add(new(SizeType.Absolute, 28));
        Control FileRow(string label, TextBox path, string filter)
        {
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
            table.ColumnStyles.Add(new(SizeType.Absolute, 100)); table.ColumnStyles.Add(new(SizeType.Percent, 100)); table.ColumnStyles.Add(new(SizeType.AutoSize));
            var browse = new Button { Text = "参照...", AutoSize = true };
            path.AllowDrop = true;
            path.DragEnter += (_, e) => e.Effect = e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files
                && File.Exists(files[0]) ? e.AllowedEffect & DragDropEffects.Copy : DragDropEffects.None;
            path.DragDrop += (_, e) =>
            {
                if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && File.Exists(files[0]))
                    path.Text = files[0];
            };
            browse.Click += (_, _) => { using var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true }; if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.FileName; };
            table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            table.Controls.Add(path, 1, 0); table.Controls.Add(browse, 2, 0); return table;
        }
        main.Controls.Add(FileRow("定義CSV", definitionPath, "定義CSV (*.csv)|*.csv|すべてのファイル (*.*)|*.*"), 0, 0);
        main.Controls.Add(FileRow("データファイル", dataPath, "データファイル (*.*)|*.*"), 0, 1);
        var options = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill };
        void Labelled(string label, Control control)
        {
            var pair = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            pair.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(8, 8, 3, 0) });
            pair.Controls.Add(control);
            options.Controls.Add(pair);
        }
        Labelled("定義文字コード", definitionEncoding); Labelled("X文字コード", textEncoding); Labelled("N文字コード", nationalEncoding);
        Labelled("区切り", separator); Labelled("区分の位置（1始まり・バイト）", kindPosition); options.Controls.Add(load);
        options.SetFlowBreak(load, true);
        Labelled("見出し表示", headingMode); Labelled("備考表示", commentMode); options.Controls.Add(indentBody); options.Controls.Add(copyImage); options.Controls.Add(saveImages);
        main.Controls.Add(options, 0, 2); main.Controls.Add(grid, 0, 3); main.Controls.Add(selectedComment, 0, 4); main.Controls.Add(status, 0, 5); Controls.Add(main);
        definitionPath.TextChanged += (_, _) => DetectPosition();
        definitionEncoding.SelectedIndexChanged += (_, _) => DetectPosition();
        nationalEncoding.SelectedIndexChanged += (_, _) => DetectPosition();
        definitionPath.TextChanged += (_, _) => MarkPending();
        dataPath.TextChanged += (_, _) => MarkPending();
        foreach (var option in new[] { definitionEncoding, textEncoding, nationalEncoding, separator })
            option.SelectedIndexChanged += (_, _) => MarkPending();
        kindPosition.ValueChanged += (_, _) => MarkPending();
        load.Click += async (_, _) => await LoadRecordsAsync();
        copyImage.Click += (_, _) => CopyAllImages();
        saveImages.Click += (_, _) => SaveAllImages();
        commentMode.SelectedIndexChanged += (_, _) => RefreshCommentDisplay();
        headingMode.SelectedIndexChanged += (_, _) => RefreshCommentDisplay();
        indentBody.CheckedChanged += (_, _) =>
        {
            if (loadedData is not null && grid.Columns.Count >= 2)
            {
                var previous = grid.Columns.Cast<DataGridViewColumn>().Skip(2).Select(c => c.Width).ToArray();
                if (indentBody.Checked) alignedWidths = previous; else indentedWidths = previous;
            }
            fieldColumnWidths = indentBody.Checked ? indentedWidths : alignedWidths;
            RefreshCommentDisplay(false);
        };
        grid.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.ColumnIndex < 0) return;
            var row = rows[e.RowIndex];
            e.Value = e.ColumnIndex switch
            {
                0 => row.Kind == "heading" ? "行番号" : row.RecordNo?.ToString() ?? "",
                1 => row.KindText ?? row.Label,
                _ => e.ColumnIndex - 2 - row.FieldOffset is var index && index >= 0 && index < row.Values.Count ? row.Values[index] : ""
            };
        };
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.CellStyle is not { } style) return;
            ApplyRowStyle(e.RowIndex, e.ColumnIndex, style);
        };
        grid.CellPainting += PaintGroupCell;
        grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= rows.Count) return;
            var row = rows[e.RowIndex];
            if (e.ColumnIndex == 1)
            {
                e.ToolTipText = row.Warning ?? row.KindText ?? row.Label;
                return;
            }
            var index = e.ColumnIndex - 2 - row.FieldOffset;
            e.ToolTipText = index >= 0 && row.FieldWarnings?.TryGetValue(index, out var issue) == true ? issue : row.Warning ?? (index >= 0 && row.Fields is { } fields && index < fields.Count
                ? fields[index].Comment + FieldDescription(row, index) : "");
        };
        grid.CurrentCellChanged += (_, _) =>
        {
            if (grid.CurrentCell is not { RowIndex: >= 0, ColumnIndex: >= 2 } cell || cell.RowIndex >= rows.Count)
            { selectedComment.Text = ""; return; }
            var selected = rows[cell.RowIndex];
            if (selected.Warning is not null && selected.Fields is null)
            { selectedComment.Text = selected.Warning + "\r\n" + (selected.Details ?? string.Join(" ", selected.Values)); return; }
            var index = cell.ColumnIndex - 2 - selected.FieldOffset;
            if (selected.Fields is not { } fields || index < 0 || index >= fields.Count)
            { selectedComment.Text = ""; return; }
            var field = fields[index];
            var warning = selected.FieldWarnings?.GetValueOrDefault(index);
            selectedComment.Text = (warning is null ? "" : "⚠ " + warning + "\r\n") + $"{field.Name} / {field.DisplayDefinition}{FieldDescription(selected, index)} の備考\r\n{field.Comment}";
        };
    }

    private bool pending;
    private int selectionRevision;

    internal void SetFiles(string definition, string? data, DefinitionTextEncoding encoding)
    {
        definitionEncoding.SelectedIndex = (int)encoding;
        definitionPath.Text = definition;
        dataPath.Text = data ?? "";
        definitionPath.Select(definitionPath.TextLength, 0);
        dataPath.Select(dataPath.TextLength, 0);
    }

    private void DetectPosition()
    {
        if (!File.Exists(definitionPath.Text)) return;
        try
        {
            var definition = MultiRecordDefinition.Read(definitionPath.Text, (DefinitionTextEncoding)definitionEncoding.SelectedIndex)
                .WithNationalEncoding((NationalTextEncoding)nationalEncoding.SelectedIndex);
            var position = definition.DetectKindPosition();
            if (position.HasValue && position.Value <= kindPosition.Maximum)
            {
                kindPosition.Value = position.Value;
                status.Text = $"区分の位置は{position.Value}バイト目です。データファイルを指定し、「読み込む」を押してください。";
            }
            else status.Text = "区分の位置を自動判定できません。位置を確認して「読み込む」を押してください。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException)
        {
            status.Text = "定義の確認エラー: " + ex.Message;
        }
    }

    private void MarkPending()
    {
        selectionRevision++;
        if (loadedData is null) return;
        pending = true;
        copyImage.Enabled = saveImages.Enabled = false;
        status.Text = $"条件が未反映です。「読み込む」を押してください。現在の表示: {Path.GetFileName(loadedDataPath)}";
    }

    private async Task LoadRecordsAsync()
    {
        var revision = selectionRevision;
        var defPath = definitionPath.Text; var filePath = dataPath.Text;
        var defEncoding = (DefinitionTextEncoding)definitionEncoding.SelectedIndex;
        var encoding = (DataEncodingProfile)textEncoding.SelectedIndex;
        var national = (NationalTextEncoding)nationalEncoding.SelectedIndex;
        var recordSeparator = (RecordSeparatorMode)separator.SelectedIndex;
        var position = (int)kindPosition.Value;
        load.Enabled = false;
        try
        {
            status.Text = "読み込んでいます...";
            using var measurementFont = (Font)dataFont.Clone();
            var dpi = grid.DeviceDpi;
            var result = await Task.Run(() =>
            {
                var definition = MultiRecordDefinition.Read(defPath, defEncoding).WithNationalEncoding(national);
                var data = MultiRecordReader.Read(filePath, definition, position, recordSeparator, encoding, national);
                var aligned = MeasureColumnWidths(definition, data, measurementFont, dpi);
                var indented = MeasureColumnWidthsForLayout(definition, data, measurementFont, dpi, true);
                return (definition, data, aligned, indented);
            });
            if (IsDisposed) return;
            if (revision != selectionRevision)
            {
                status.Text = "読込中に条件が変わりました。もう一度「読み込む」を押してください。";
                return;
            }
            pending = false;
            alignedWidths = result.aligned; indentedWidths = result.indented;
            fieldColumnWidths = indentBody.Checked ? indentedWidths : alignedWidths;
            // Use the paths and conditions of the loaded records, even if another file is selected later.
            loadedDefinitionPath = defPath;
            loadedDataPath = filePath;
            loadedFormat = $"固定長 / {result.data.Endings?.Describe()} / X項目: {JapaneseEncodings.Name(encoding)} / 型N: {NationalTextEncodingHelper.DisplayName(national)}";
            if (result.data.IncompleteReason is not null) loadedFormat = "【読込中断・読込分のみ】 " + loadedFormat;
            Populate(result.definition, result.data);
            var records = result.data.Records;
            var counts = records.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Count());
            var warnings = records.Count(r => r.Warning is not null);
            var orphans = records.Count(r => r.MissingHeader);
            status.Text = $"{records.Count:N0}レコード / ヘッダー {counts.GetValueOrDefault('1')}件 / 明細 {counts.GetValueOrDefault('2')}件"
                + (result.definition.Trailer.Count > 0 ? $" / TRAILER {counts.GetValueOrDefault('8')}件" : "")
                + (result.definition.End.Count > 0 ? $" / END {counts.GetValueOrDefault('9')}件" : "")
                + (counts.ContainsKey('?') ? $" / 不明 {counts['?']}件" : "")
                + $" / 警告 {warnings:N0}件"
                + (orphans > 0 ? $" / 親不明の明細 {orphans}件" : "")
                + $" / {result.data.Endings?.Describe()}"
                + (result.data.IncompleteReason is null ? "" : "　⚠ " + result.data.IncompleteReason);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException)
        { if (!IsDisposed) { status.Text = "読込エラー: " + ex.Message; MessageBox.Show(this, ex.Message, "ヘッダー・明細の読込", MessageBoxButtons.OK, MessageBoxIcon.Warning); } }
        finally { if (!IsDisposed) load.Enabled = true; }
    }

    private static string FieldDescription(ViewRow row, int index)
    {
        if (row.Kind != "value" || row.Fields is null || index >= row.Values.Count) return "";
        var field = row.Fields[index];
        return ValueLabels.Description(field.Comment, row.Values[index]);
    }

    private void Populate(MultiRecordDefinition definition, MultiRecordReadResult data)
    {
        loadedDefinition = definition; loadedData = data;
        var result = new List<ViewRow>();
        var headingShown = new HashSet<char>();
        var commentShown = new HashSet<char>();
        static string LabelFor(char kind) => kind switch
        {
            '1' => "HEAD", '2' => "BODY", '8' => "TRAILER", '9' => "END", _ => "不明"
        };
        // A single marker field can describe every layout. The first name for each code wins.
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kind in definition.Kinds)
            foreach (var field in definition.ForKind(kind).Where(f => f.Name.Trim() == "レコード区分"))
                foreach (var pair in ValueLabels.Entries(field.Comment))
                    names.TryAdd(pair.Key, pair.Value);
        string DisplayName(char kind) => kind == '?' ? LabelFor(kind) : names.GetValueOrDefault(kind.ToString(), LabelFor(kind));
        int Offset(char kind) => kind == '2' && indentBody.Checked ? 1 : 0;
        void Headings(char kind, bool groupStart, bool initial = false)
        {
            var fields = definition.ForKind(kind);
            var offset = Offset(kind);
            bool Show(int mode, HashSet<char> shown) => mode switch
            {
                0 => groupStart,
                1 => !initial,
                2 => shown.Add(kind),
                _ => false
            };
            if (Show(headingMode.SelectedIndex, headingShown))
            {
                result.Add(new(DisplayName(kind) + " 見出し", "heading", fields.Select(f => f.Name).ToArray(), Fields: fields, FieldOffset: offset));
                result.Add(new("型", "type", fields.Select(f => f.DisplayDefinition).ToArray(), Fields: fields, FieldOffset: offset));
            }
            if (Show(commentMode.SelectedIndex, commentShown) && fields.Any(f => !string.IsNullOrEmpty(f.Comment)))
                result.Add(new("備考", "comment", fields.Select(f => f.Comment).ToArray(), Fields: fields, FieldOffset: offset));
        }
        if (headingMode.SelectedIndex == 2)
            foreach (var kind in definition.Kinds) Headings(kind, false, initial: true);

        char? previousKind = null;
        foreach (var record in data.Records)
        {
            var start = result.Count;
            var kind = record.Kind;
            if (kind != '?') Headings(kind, kind == '1' || previousKind != kind);
            var fields = kind == '?' ? null : definition.ForKind(kind);
            var values = kind == '?' ? new[] { "不明" } : record.Values;
            var details = kind == '?' ? string.Join(" ", record.Values) : null;
            result.Add(new(LabelFor(kind), "value", values, record.Warning, fields, record.FieldWarnings, record.FileRow, details, Offset(kind), $"{record.DisplayMarker} {DisplayName(kind)}"));
            if (kind == '1') result[start] = result[start] with { GroupStart = true };
            // Unknown records are warnings, not boundaries between runs of detail rows.
            if (kind != '?') previousKind = kind;
        }
        grid.RowCount = 0; grid.Columns.Clear(); rows = result;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "RecordNumber", Width = 80, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        var kindWidth = names.Count == 0 ? 160 : Math.Clamp(definition.Kinds.Max(kind =>
            TextRenderer.MeasureText(DisplayName(kind) + " 見出し", grid.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + 12), 160, 360);
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Kind", Width = kindWidth, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        var count = definition.Kinds.Max(kind => definition.ForKind(kind).Count + Offset(kind));
        for (var i = 0; i < count; i++) grid.Columns.Add(new DataGridViewTextBoxColumn { Name = $"Field{i + 1}", Width = fieldColumnWidths is { } widths && i < widths.Length ? widths[i] : 150, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.RowCount = rows.Count;
        copyImage.Enabled = saveImages.Enabled = !pending && rows.Count > 0;
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Kind == "comment")
            {
                grid.Rows[i].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                grid.Rows[i].Height = Math.Max(46, commentFont.Height * 3 + 6);
            }
        grid.Invalidate();
    }

    private void ApplyRowStyle(int rowIndex, int columnIndex, DataGridViewCellStyle style)
    {
        var row = rows[rowIndex];
        style.Alignment = DataGridViewContentAlignment.TopLeft;
        if (columnIndex >= 2 && row.FieldWarnings?.ContainsKey(columnIndex - 2 - row.FieldOffset) == true)
        { style.BackColor = Color.FromArgb(255, 190, 170); style.ForeColor = Color.DarkRed; }
        else if (row.Warning is not null && (row.FieldWarnings is null || columnIndex < 2)) style.BackColor = Color.FromArgb(255, 235, 210);
        else if (row.Kind == "value" && row.Label == "HEAD") style.BackColor = Color.FromArgb(220, 240, 250);
        else if (row.Kind == "value" && row.Label == "BODY") style.BackColor = Color.White;
        else if (row.Kind == "value" && row.Label == "TRAILER") style.BackColor = Color.FromArgb(232, 226, 250);
        else if (row.Kind == "value" && row.Label == "END") style.BackColor = Color.FromArgb(222, 236, 231);
        else if (row.Kind == "heading") style.BackColor = Color.FromArgb(204, 232, 204);
        else if (row.Kind == "type") style.BackColor = Color.FromArgb(226, 242, 226);
        else if (row.Kind == "comment") { style.BackColor = Color.FromArgb(255, 248, 220); style.ForeColor = CommentDisplayStyle.ForeColor; style.Font = commentFont; }
        else if (columnIndex < 2) style.BackColor = Color.FromArgb(226, 242, 226);
    }

    internal static string ShowSpaces(string value) => value.Replace(' ', '\uFF65').Replace('\u3000', '\u25A1');

    private static int[] MeasureColumnWidths(MultiRecordDefinition definition, MultiRecordReadResult data, Font font, int dpi)
        => MeasureColumnWidthsForLayout(definition, data, font, dpi, false);

    private static int[] MeasureColumnWidthsForLayout(MultiRecordDefinition definition, MultiRecordReadResult data, Font font, int dpi, bool indent)
    {
        var count = definition.Kinds.Max(kind => definition.ForKind(kind).Count + (kind == '2' && indent ? 1 : 0));
        var widths = Enumerable.Repeat(80, count).ToArray();
        using var bitmap = new Bitmap(1, 1);
        bitmap.SetResolution(dpi, dpi);
        using var graphics = Graphics.FromImage(bitmap);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        var cache = new Dictionary<string, int>();
        void Include(int index, string text)
        {
            if (index >= widths.Length || widths[index] >= 65536) return;
            var visible = ShowSpaces(text);
            foreach (var line in visible.Split(['\r', '\n']))
            {
                if (!cache.TryGetValue(line, out var width))
                {
                    width = line.Length == 0 ? 0 : TextRenderer.MeasureText(graphics, line, font, Size.Empty, flags).Width;
                    if (cache.Count < 4096 && line.Length < 256) cache[line] = width;
                }
                widths[index] = (int)Math.Min(65536L, Math.Max(widths[index], (long)width + 16));
            }
        }
        foreach (var kind in definition.Kinds)
        {
            var fields = definition.ForKind(kind);
            for (var i = 0; i < fields.Count; i++)
            {
                var index = i + (indent && kind == '2' ? 1 : 0);
                Include(index, fields[i].Name);
                Include(index, fields[i].DisplayDefinition);
            }
        }
        foreach (var record in data.Records)
            if (record.Kind != '?')
                for (var i = 0; i < record.Values.Count; i++) Include(i + (indent && record.Kind == '2' ? 1 : 0), record.Values[i]);
        return widths;
    }

    private void PaintGroupCell(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        PaintVisibleSpaces(sender, e);
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || !rows[e.RowIndex].GroupStart || e.Graphics is not { } graphics) return;
        if (!e.Handled) e.Paint(e.ClipBounds, e.PaintParts);
        using var pen = new Pen(Color.FromArgb(70, 105, 140), 2);
        graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Top + 1, e.CellBounds.Right, e.CellBounds.Top + 1);
        e.Handled = true;
    }

    private void PaintVisibleSpaces(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.ColumnIndex < 2 || rows[e.RowIndex].Kind != "value"
            || e.Graphics is not { } graphics || e.CellStyle is not { } style) return;
        var value = e.FormattedValue?.ToString() ?? "";
        if (!value.Contains(' ') && !value.Contains('\u3000')) return;
        var visible = ShowSpaces(value);
        e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
        var selected = (e.State & DataGridViewElementStates.Selected) != 0;
        var font = style.Font ?? grid.Font;
        var flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
            | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
        var state = graphics.Save();
        try
        {
            graphics.SetClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds), System.Drawing.Drawing2D.CombineMode.Intersect);
            var x = e.CellBounds.Left + style.Padding.Left + 4;
            var y = e.CellBounds.Top + style.Padding.Top + 2;
            if (!selected)
            {
                using var brush = new SolidBrush(Color.FromArgb(255, 250, 205));
                var start = -1;
                for (var i = 0; i <= value.Length; i++)
                {
                    var space = i < value.Length && value[i] is ' ' or '\u3000';
                    if (space && start < 0) start = i;
                    if (space || start < 0) continue;
                    int Measure(string text) => text.Length == 0 ? 0 : TextRenderer.MeasureText(graphics, text, font, Size.Empty, flags).Width;
                    var left = x + Measure(visible[..start]);
                    var width = Measure(visible[start..i]);
                    if (width > 0) graphics.FillRectangle(brush, left, y, width, font.Height + 2);
                    start = -1;
                }
            }
            TextRenderer.DrawText(graphics, visible, font, new Point(x, y), selected ? style.SelectionForeColor : style.ForeColor, flags);
        }
        finally { graphics.Restore(state); }
        e.Handled = true;
    }

    private void RefreshCommentDisplay(bool preserveWidths = true)
    {
        if (loadedDefinition is null || loadedData is null) return;
        var first = grid.FirstDisplayedScrollingRowIndex;
        var record = first >= 0 ? rows.Skip(first).Select(r => r.RecordNo).FirstOrDefault(n => n.HasValue) : null;
        var horizontal = grid.HorizontalScrollingOffset;
        var selectedRow = grid.CurrentCell?.RowIndex ?? -1;
        var selectedColumn = grid.CurrentCell?.ColumnIndex ?? -1;
        var selectedField = selectedRow >= 0 && selectedRow < rows.Count && selectedColumn >= 2
            ? selectedColumn - 2 - rows[selectedRow].FieldOffset : -1;
        var widths = grid.Columns.Cast<DataGridViewColumn>().Select(c => c.Width).ToArray();
        Populate(loadedDefinition, loadedData);
        for (var i = 0; i < Math.Min(preserveWidths ? widths.Length : 2, grid.ColumnCount); i++) grid.Columns[i].Width = widths[i];
        if (!preserveWidths && selectedRow >= 0 && selectedRow < rows.Count && selectedColumn >= 0)
        {
            var targetColumn = selectedColumn < 2 ? selectedColumn : selectedField >= 0 ? selectedField + 2 + rows[selectedRow].FieldOffset : 1;
            if (targetColumn < grid.ColumnCount) grid.CurrentCell = grid[targetColumn, selectedRow];
        }
        if (!preserveWidths && first >= 0 && first < grid.RowCount)
            grid.FirstDisplayedScrollingRowIndex = first;
        else if (record is not null)
        {
            var newRow = rows.ToList().FindIndex(r => r.RecordNo == record);
            if (newRow >= 0) grid.FirstDisplayedScrollingRowIndex = newRow;
        }
        if (grid.IsHandleCreated) grid.HorizontalScrollingOffset = Math.Min(horizontal, Math.Max(0, grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) - grid.ClientSize.Width));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { commentFont.Dispose(); dataFont.Dispose(); }
    }
}

public sealed partial class MainForm
{
    private void OpenMultiLayoutView()
    {
        using var view = new MultiRecordViewForm(displayFont);
        view.ShowDialog(this);
    }
}
