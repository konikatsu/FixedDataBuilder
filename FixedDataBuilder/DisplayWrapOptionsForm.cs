using System.Globalization;
using System.Text;

namespace FixedDataBuilder;

public enum WrapUnit { Bytes, DisplayColumns }

// The existing property names preserve compatibility with callers that specify byte-based options.
public sealed record DisplayWrapOptions(bool Enabled = false, int ThresholdBytes = 20, int LineBytes = 20,
    bool LimitDisplay = false, int MaxCharacters = 100, int HeaderMinimumCharacters = 10, WrapUnit Unit = WrapUnit.Bytes);

public sealed class DisplayWrapOptionsForm : Form
{
    private readonly CheckBox enabled = new() { Name = "WrapEnabled", Text = "折り返し表示", AutoSize = true, Location = new Point(20, 20) };
    private readonly ComboBox unit = new() { Name = "WrapUnit", DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(330, 60), Width = 195 };
    private readonly NumericUpDown threshold = new() { Name = "WrapThresholdBytes", Minimum = 1, Maximum = 1000000, Location = new Point(330, 100), Width = 120 };
    private readonly NumericUpDown width = new() { Name = "WrapLineBytes", Minimum = 1, Maximum = 1000000, Location = new Point(330, 140), Width = 120 };
    private readonly CheckBox limit = new() { Name = "LimitDisplay", Text = "表示する文字数に上限を設定", AutoSize = true, Location = new Point(20, 183) };
    private readonly NumericUpDown maxCharacters = new() { Name = "MaxDisplayCharacters", Minimum = 1, Maximum = 1000000, Width = 120, Location = new Point(330, 220) };
    private readonly NumericUpDown headerMinimumCharacters = new() { Name = "HeaderMinimumCharacters", Minimum = 1, Maximum = 200, Width = 120, Location = new Point(330, 268) };
    public DisplayWrapOptions Options => new(enabled.Checked, (int)threshold.Value, (int)width.Value, limit.Checked, (int)maxCharacters.Value, (int)headerMinimumCharacters.Value,
        unit.SelectedIndex == 0 ? WrapUnit.DisplayColumns : WrapUnit.Bytes);
    public DisplayWrapOptionsForm(DisplayWrapOptions current)
    {
        Text = "折り返し表示設定";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(550, 510);
        enabled.Checked = current.Enabled;
        unit.Items.AddRange(["表示桁（半角1・全角2）", "バイト（従来）"]);
        unit.SelectedIndex = current.Unit == WrapUnit.DisplayColumns ? 0 : 1;
        threshold.Value = Math.Clamp(current.ThresholdBytes, 1, 1000000);
        width.Value = Math.Clamp(current.LineBytes, 1, 1000000);
        limit.Checked = current.LimitDisplay;
        maxCharacters.Value = Math.Clamp(current.MaxCharacters, 1, 1000000);
        headerMinimumCharacters.Value = Math.Clamp(current.HeaderMinimumCharacters, 1, 200);
        var unitLabel = new Label { Text = "折り返しの単位", AutoSize = true, Location = new Point(20, 64) };
        var maxLabel = new Label { Text = "表示する最大文字数", AutoSize = true, Location = new Point(20, 224) };
        var target = new Label { AutoSize = true, Location = new Point(20, 104) };
        var line = new Label { AutoSize = true, Location = new Point(20, 144) };
        var headerMinimumLabel = new Label { Text = "列の最小幅（半角文字数）", AutoSize = true, Location = new Point(20, 272) };
        var headerHelp = new Label
        {
            Text = "項目名の折り返しに使う幅です。10は全角で約5文字分。\r\nデータが長い列は広がります。折り返し表示がオフでも設定できます。\r\n比較画面には、折り返し設定とともに次に開くときに引き継ぎます。",
            Location = new Point(20, 306), Size = new Size(510, 54)
        };
        var help = new Label
        {
            Location = new Point(20, 374), Size = new Size(510, 76)
        };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(350, 463), Width = 80 };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Location = new Point(445, 463), Width = 85 };
        void UpdateUnit()
        {
            var columns = unit.SelectedIndex == 0;
            target.Text = columns ? "折り返す対象の長さ（表示桁以上）" : "折り返す対象の長さ（バイト以上）";
            line.Text = columns ? "1行の長さ（表示桁）" : "1行の長さ（バイト）";
            help.Text = (columns ? "表示桁は半角1・全角2。100桁なら全角50文字。" : "文字コードに応じたバイト数で折り返します。")
                + "\r\n文字数の上限を超えた部分は画面だけ省略し、末尾に…を表示。\r\n日本語・絵文字などの文字の途中では分割しません。\r\n保存・Excel出力・HEXは元の値です。";
        }
        void UpdateEnabled()
        {
            threshold.Enabled = width.Enabled = target.Enabled = line.Enabled = limit.Enabled = unit.Enabled = unitLabel.Enabled = enabled.Checked;
            maxCharacters.Enabled = maxLabel.Enabled = enabled.Checked && limit.Checked;
        }
        enabled.CheckedChanged += (_, _) => UpdateEnabled();
        limit.CheckedChanged += (_, _) => UpdateEnabled();
        unit.SelectedIndexChanged += (_, _) => UpdateUnit();
        Controls.AddRange([enabled, unitLabel, unit, target, threshold, line, width, limit, maxLabel, maxCharacters,
            headerMinimumLabel, headerMinimumCharacters, headerHelp, help, ok, cancel]);
        AcceptButton = ok;
        CancelButton = cancel;
        UpdateEnabled();
        UpdateUnit();
    }
}

public static class DisplayTextLimiter
{
    public static string Limit(string value, int maxCharacters, out bool truncated)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);
        var starts = StringInfo.ParseCombiningCharacters(value);
        truncated = starts.Length > maxCharacters;
        return truncated ? value[..starts[maxCharacters]] : value;
    }
}

public static class ByteTextWrapper
{
    /// <summary>Wrap without splitting Unicode text elements. A single element wider
    /// than the byte budget stays intact on its own line.</summary>
    public static IReadOnlyList<string> Lines(string value, Encoding encoding, int lineBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineBytes);
        var lines = new List<string>();
        foreach (var sourceLine in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var current = new StringBuilder();
            var bytes = 0;
            var elements = StringInfo.GetTextElementEnumerator(sourceLine);
            while (elements.MoveNext())
            {
                var element = elements.GetTextElement();
                var size = encoding.GetByteCount(element);
                if (bytes > 0 && bytes + size > lineBytes)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    bytes = 0;
                }
                current.Append(element);
                bytes += size;
            }
            lines.Add(current.ToString());
        }
        return lines;
    }
}

public static class DisplayColumnText
{
    // One text element stays intact, including combining marks and emoji sequences.
    private static int ElementWidth(string element)
    {
        var width = 0;
        foreach (var rune in element.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark or UnicodeCategory.Format or UnicodeCategory.Control) continue;
            var value = rune.Value;
            var wide = UnicodeDisplayWidth.IsWide(value) || value is >= 0x1F1E6 and <= 0x1F1FF;
            width = Math.Max(width, wide ? 2 : 1);
        }
        if (width > 0 && (element.Contains('\uFE0F') || element.Contains('\u20E3'))) width = 2;
        return width;
    }

    public static int Count(string value)
    {
        var total = 0;
        var elements = StringInfo.GetTextElementEnumerator(value);
        while (elements.MoveNext()) total = checked(total + ElementWidth(elements.GetTextElement()));
        return total;
    }

    public static IReadOnlyList<string> Lines(string value, int lineColumns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineColumns);
        var lines = new List<string>();
        foreach (var sourceLine in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var current = new StringBuilder();
            var columns = 0;
            var elements = StringInfo.GetTextElementEnumerator(sourceLine);
            while (elements.MoveNext())
            {
                var element = elements.GetTextElement();
                var size = ElementWidth(element);
                if (columns > 0 && columns + size > lineColumns)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    columns = 0;
                }
                current.Append(element);
                columns += size;
            }
            lines.Add(current.ToString());
        }
        return lines;
    }
}
