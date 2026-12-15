namespace FixedDataBuilder;

internal sealed class DefinitionSwitchForm : Form
{
    public DefinitionSwitchForm(int dataColumns, int definitionColumns)
    {
        Text = "定義の切り替え";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14);

        var message = new Label
        {
            AutoSize = true,
            Text = $"現在のデータは {dataColumns} 列、新しい定義は {definitionColumns} 列です。\r\n" +
                "列数が異なるため、データを引き継げません。\r\n\r\n" +
                "画面のデータをクリアして、新しい定義を開きますか？\r\n元のデータファイルは削除されません。"
        };
        var clear = new Button { AutoSize = true, Text = "データをクリアして開く", DialogResult = DialogResult.OK };
        var cancel = new Button { AutoSize = true, Text = "現在のままにする", DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0, 14, 0, 0) };
        buttons.Controls.AddRange([clear, cancel]);
        var content = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Dock = DockStyle.Fill };
        content.Controls.Add(message);
        content.Controls.Add(buttons);
        Controls.Add(content);
        AcceptButton = CancelButton = cancel;
        ActiveControl = cancel;
    }
}
