namespace FixedDataBuilder;

internal sealed class ColumnExcelOptionsForm : Form
{
    private readonly RadioButton all = new() { Text = "全ページ", AutoSize = true };
    private readonly NumericUpDown columns = new() { Minimum = 1, Value = 1, Width = 62, Enabled = false };
    private readonly Button paste = new() { Text = "Excelへ貼り付け", AutoSize = true, Enabled = false, DialogResult = DialogResult.OK };
    private readonly Label destination = new() { AutoSize = true, MaximumSize = new Size(480, 0), Text = "貼り付け先は未選択です。" };

    public ExcelCaptureTarget? Target { get; private set; }
    public bool AllPages => all.Checked;
    public int Columns => AllPages ? (int)columns.Value : 1;

    public ColumnExcelOptionsForm(int currentPage, int pageCount)
    {
        Text = "段組みビューの画像をExcelへ貼り付け";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(12), Dock = DockStyle.Fill };
        var scope = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var current = new RadioButton { Text = $"このページ（{currentPage}ページ目）", AutoSize = true, Checked = true };
        all.Text = $"全ページ（{pageCount}枚）";
        all.Enabled = pageCount > 1;
        columns.Maximum = Math.Min(100, pageCount);
        all.CheckedChanged += (_, _) => columns.Enabled = AllPages;
        scope.Controls.AddRange([current, all, new Label { AutoSize = true, Text = "横に並べる枚数",
            Margin = new Padding(16, 6, 3, 0) }, columns]);
        var select = new Button { Text = "Excelの選択位置を取得", AutoSize = true };
        select.Click += (_, _) => SelectTarget();
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.AddRange([paste, cancel]);
        CancelButton = cancel;
        layout.Controls.AddRange([scope, new Label { AutoSize = true,
            Text = "Excelで貼り付け開始セルを選んでから、下のボタンで位置を取得してください。" },
            select, destination, new Label { AutoSize = true, Text = "画像の保存先は不要です。貼り付け後にExcelでブックを保存してください。" }, buttons]);
        Controls.Add(layout);
    }

    private void SelectTarget()
    {
        Target = null;
        paste.Enabled = false;
        try
        {
            Target = ExcelCapturePlacement.CurrentTarget();
            destination.ForeColor = SystemColors.ControlText;
            destination.Text = $"貼り付け先　{Target.Workbook} ／ {Target.Sheet} ／ {Target.Address}";
            paste.Enabled = true;
        }
        catch (Exception ex)
        {
            destination.ForeColor = Color.Firebrick;
            destination.Text = ex.Message;
        }
    }
}
