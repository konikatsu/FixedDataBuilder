using System.Text;
using FixedDataBuilder;

internal static partial class Program
{
    private static void RunDisplayColumnWrapTests(string repo)
    {
        Test("Display columns count half-width one and full-width two", () =>
        {
            Equal(12, DisplayColumnText.Count("ABC調ｱ１２　"));
            Equal(1, DisplayColumnText.Count("e\u0301"));
            Equal(2, DisplayColumnText.Count("👩‍👩‍👧‍👦"));
            Equal(2, DisplayColumnText.Count("🇯🇵"));
            Equal(2, DisplayColumnText.Count("❤️"));
            Equal("A調|BC", string.Join("|", DisplayColumnText.Lines("A調BC", 3)));
            Equal("調|A", string.Join("|", DisplayColumnText.Lines("調A", 1)));
            Equal("AB||調|", string.Join("|", DisplayColumnText.Lines("AB\r\n\r\n調\n", 20)));
        });
        Test("One hundred Japanese characters wrap into two 100-column lines", () =>
        {
            var value = new string('調', 100);
            Equal(200, DisplayColumnText.Count(value));
            var lines = DisplayColumnText.Lines(value, 100);
            Equal(2, lines.Count); Equal(50, lines[0].Length); Equal(50, lines[1].Length);
            Equal(value, string.Concat(lines));
            Equal(4, ByteTextWrapper.Lines(value, Encoding.UTF8, 100).Count);
        });
        Test("Main display uses column widths and retains byte mode and raw values", () =>
        {
            foreach (var recordRows in new[] { false, true })
            {
                using var form = new MainForm(["--definition", Path.Combine(repo, "samples", "csv-import-definition.csv"),
                    "--data", Path.Combine(repo, "samples", "csv-import-data-utf8.csv"), "--layout", recordRows ? "record" : "field"]);
                var values = Get<List<List<string>>>(form, "records");
                var original = new string('調', 100); values[0][0] = original;
                Invoke(form, "RefreshGrid");
                var row = recordRows ? (int)Invoke(form, "RecordRowsDataStartIndex")! : 0;
                var column = recordRows ? 1 : 2;
                Equal(WrapUnit.DisplayColumns, Get<DisplayWrapOptions>(form, "displayWrapOptions").Unit);
                Invoke(form, "ApplyDisplayWrapOptions", new DisplayWrapOptions(true, 100, 100, Unit: WrapUnit.DisplayColumns));
                var lines = (IReadOnlyList<string>)Invoke(form, "WrappedDisplayLines", row, column)!;
                Equal(2, lines.Count); Equal(new string('調', 50), lines[0]); Equal(original, string.Concat(lines));
                Equal(original, values[0][0]); Equal(false, Get<bool>(form, "hasUnsavedChanges"));
                Invoke(form, "ApplyDisplayWrapOptions", new DisplayWrapOptions(true, 100, 100, Unit: WrapUnit.Bytes));
                var byteLines = (IReadOnlyList<string>)Invoke(form, "WrappedDisplayLines", row, column)!;
                Equal(4, byteLines.Count); Equal(33, byteLines[0].Length); Equal(original, string.Concat(byteLines));
            }
        });
        Test("Display-column wrapping is independent of UTF-8 UTF-16 and UTF-32", () =>
        {
            foreach (var codec in new[] { CsvTextEncoding.Utf8, CsvTextEncoding.Utf16Le, CsvTextEncoding.Utf32Le })
            {
                var value = new string('調', 100);
                var data = ComparisonDataSet.FromRecords([new("項目", FieldDataType.FullWidthText, 100)],
                    new[] { new[] { value } }, new(DataFileFormat.Csv, codec));
                using var form = new VisualComparisonForm(data, wrapOptions: new DisplayWrapOptions(true, 100, 100, Unit: WrapUnit.DisplayColumns));
                var pane = VisualPane(form, false);
                var lines = (IReadOnlyList<string>)Invoke(pane, "ComparisonDisplayLines", 0, 0)!;
                Equal(2, lines.Count); Equal(new string('調', 50), lines[0]); Equal(value, string.Concat(lines));
            }
        });
        Test("Wrap settings default to display columns and can switch to the original byte mode", () =>
        {
            using var main = new MainForm();
            using var dialog = new DisplayWrapOptionsForm(Get<DisplayWrapOptions>(main, "displayWrapOptions"));
            var unit = dialog.Controls.OfType<ComboBox>().Single(c => c.Name == "WrapUnit");
            Equal(0, unit.SelectedIndex); Equal(WrapUnit.DisplayColumns, dialog.Options.Unit);
            unit.SelectedIndex = 1; Equal(WrapUnit.Bytes, dialog.Options.Unit);
            Equal(true, dialog.Controls.OfType<Label>().Any(c => c.Text.Contains("バイト以上")));
        });
        var realData = Environment.GetEnvironmentVariable("FDB_WRAP_TEST_INPUT");
        if (!string.IsNullOrWhiteSpace(realData))
        {
            Test("Provided record 37 field 62 wraps 100 Japanese characters at 50", () =>
            {
                var before = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(realData));
                var rows = CsvDataReader.ReadRows(realData, CsvTextEncoding.Utf8);
                Equal(42, rows.Count);
                var value = rows[36][61]; Equal(new string('調', 100), value);
                var lines = DisplayColumnText.Lines(value, 100);
                Equal(2, lines.Count); Equal(new string('調', 50), lines[0]); Equal(new string('調', 50), lines[1]);
                Equal(true, before.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(realData))));
            });
        }
    }
}
