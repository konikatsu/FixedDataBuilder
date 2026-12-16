using System.Text;
using FixedDataBuilder;

internal static partial class Program
{
    private static void RunMultiLayoutTests(string repo)
    {
        var definitionPath = Path.Combine(temporaryDirectory, "multi-definition.csv");
        File.WriteAllText(definitionPath, "レコード区分,項目名,定義,備考\r\n1,区分,9(2),\"番号,備考\"\r\n1,種別,X(1),\r\n1,レコード区分,X(1),\r\n1,ヘッダー名,X(4),ヘッダー備考\r\n2,区分,9(2),\r\n2,種別,X(1),\r\n2,レコード区分,X(1),\r\n2,明細名,X(4),\"明細\r\n備考\"\r\n", new UTF8Encoding(false));
        var definition = MultiRecordDefinition.Read(definitionPath);
        var extendedPath = Path.Combine(temporaryDirectory, "multi-extended.csv");
        File.WriteAllText(extendedPath, "レコード区分,項目名,定義,備考\r\n" +
            "1, レコード区分,X(1),\r\n1,開始,X(4),\r\n2,　レコード区分,9(1),\r\n2,データ,9(4),\r\n" +
            "8,レコード区分,X(1),\r\n8,件数,X(1),集計\r\n8,分類,X(1),\r\n8,合計,X(2),合計額\r\n" +
            "9,レコード区分,X(1),\r\n9,総件数,X(4),終了\r\n", new UTF8Encoding(true));
        var extended = MultiRecordDefinition.Read(extendedPath);
        Test("Multi-layout detection requires a layout header and a common one-byte marker", () =>
        {
            Equal(true, MultiRecordDefinition.IsLayoutFile(extendedPath));
            Equal(false, MultiRecordDefinition.IsLayoutFile(Path.Combine(repo, "samples", "basic-definition.csv")));
            Equal(4, definition.DetectKindPosition());
            Equal(1, extended.DetectKindPosition());
            Equal(null, (extended with { End = definition.Detail }).DetectKindPosition());
            Equal("1289", string.Concat(extended.WithNationalEncoding(NationalTextEncoding.Utf32).Kinds));
            Equal("12", string.Concat(definition.Kinds));
        });
        Test("One marker comment names all layouts but cannot legitimize an unknown record", () =>
        {
            var csv = Path.Combine(temporaryDirectory, "named-layout.csv");
            var dat = Path.Combine(temporaryDirectory, "named-layout.dat");
            File.WriteAllText(csv, File.ReadAllText(extendedPath)
                .Replace("1, レコード区分,X(1),", "1, レコード区分,X(1),確認。val={1:ヘッダー;2:入金明細;8:集計;9:終了;3:対象外}")
                .Replace("2,データ,9(4),", "2,データ,9(4),処理。val={1:別コード;0001:新規}"));
            File.WriteAllText(dat, "1HEAD\r\n20001\r\n3????\r\n20002\r\n82A12\r\n90006\r\n");
            using var view = new MultiRecordViewForm();
            Invoke(view, "SetFiles", csv, dat, DefinitionTextEncoding.Auto);
            CompleteCaptureTask((Task)Invoke(view, "LoadRecordsAsync")!);
            var grid = Get<DataGridView>(view, "grid");
            Equal(true, Enumerable.Range(0, grid.RowCount).Any(i => Equals("入金明細 見出し", grid[1, i].Value)));
            Get<ComboBox>(view, "headingMode").SelectedIndex = 3;
            Get<ComboBox>(view, "commentMode").SelectedIndex = 3;
            Equal("1 ヘッダー|2 入金明細|3 不明|2 入金明細|8 集計|9 終了",
                string.Join("|", Enumerable.Range(0, grid.RowCount).Select(i => grid[1, i].Value)));
            Equal(true, Get<Label>(view, "status").Text.Contains("警告 1件"));
            var style = new DataGridViewCellStyle();
            Invoke(view, "ApplyRowStyle", 0, 1, style);
            Equal(Color.FromArgb(220, 240, 250), style.BackColor);
            grid.CurrentCell = grid[4, 1];
            Equal("0001", grid.CurrentCell.Value);
            var details = Get<TextBox>(view, "selectedComment");
            Equal(true, details.Text.Contains("名称: 新規"));
            grid.CurrentCell = grid[4, 3];
            Equal(false, details.Text.Contains("名称:"));
        });
        Test("TRAILER and END remain visible after an invalid marker and an invalid numeric field", () =>
        {
            var path = Path.Combine(temporaryDirectory, "four-kinds.dat");
            File.WriteAllText(path, "1HEAD\r\n20001\r\n3????\r\n2ABCD\r\n82A12\r\n90006\r\n");
            var result = MultiRecordReader.Read(path, extended, 1, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("12?289", string.Concat(result.Records.Select(r => r.Kind)));
            Equal(true, result.Records[3].FieldWarnings!.ContainsKey(1));
            Equal(null, result.IncompleteReason);
            using var view = new MultiRecordViewForm();
            Invoke(view, "SetFiles", extendedPath, path, DefinitionTextEncoding.Auto);
            Equal(1m, Get<NumericUpDown>(view, "kindPosition").Value);
            CompleteCaptureTask((Task)Invoke(view, "LoadRecordsAsync")!);
            var grid = Get<DataGridView>(view, "grid");
            Equal(6, grid.ColumnCount);
            int Row(string label) => Enumerable.Range(0, grid.RowCount).Single(i => Equals(label, grid[1, i].Value));
            var trailer = Row("8 TRAILER");
            Equal("5", grid[0,trailer].Value);
            Equal("12", grid[5,trailer].Value);
            Equal("0006", grid[3,Row("9 END")].Value);
            var style = new DataGridViewCellStyle();
            Invoke(view, "ApplyRowStyle", trailer, 2, style);
            Equal(Color.FromArgb(232, 226, 250), style.BackColor);
            Invoke(view, "ApplyRowStyle", Row("9 END"), 2, style);
            Equal(Color.FromArgb(222, 236, 231), style.BackColor);
            Get<ComboBox>(view, "headingMode").SelectedIndex = 2;
            Equal(true, Row("HEAD 見出し") < Row("BODY 見出し") && Row("BODY 見出し") < Row("TRAILER 見出し")
                && Row("TRAILER 見出し") < Row("END 見出し") && Row("END 見出し") < Row("1 HEAD"));
            Equal("合計額", grid[5,Row("TRAILER 見出し")+2].Value);
            Get<TextBox>(view, "dataPath").Text = "changed.dat";
            Get<CheckBox>(view, "indentBody").Checked = false;
            Equal(false, Get<Button>(view, "copyImage").Enabled);
            Equal(false, Get<Button>(view, "saveImages").Enabled);
        });
        Test("Distinct trailer and end lengths are used without line breaks, including safe unknown handling", () =>
        {
            var path = Path.Combine(temporaryDirectory, "extended-no-breaks.dat");
            var variable = extended with { End = [new("レコード区分", FieldDataType.Text, 1), new("件数", FieldDataType.Text, 2)] };
            File.WriteAllText(path, "1HEAD2000182A129061NEXT3????");
            var result = MultiRecordReader.Read(path, variable, 1, RecordSeparatorMode.None, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("12891?", string.Concat(result.Records.Select(r => r.Kind)));
            Equal("06", result.Records[3].Values[1]);
            Equal("NEXT", result.Records[4].Values[1]);
            Equal(true, result.IncompleteReason is not null);
        });
        Test("Multi definition retains independent field names, quoted notes and physical lengths", () =>
        {
            Equal(4, definition.Header.Count); Equal(4, definition.Detail.Count);
            Equal("番号,備考", definition.Header[0].Comment);
            Equal("明細\r\n備考", definition.Detail[3].Comment);
            Equal(8, definition.Header.Sum(x => x.StorageByteLength)); Equal(8, definition.Detail.Sum(x => x.StorageByteLength));
        });
        Test("Multiple header groups preserve record order, literal spaces, notes and source bytes", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-groups.dat");
            var original = Encoding.ASCII.GetBytes("01A1H  1\r\n01A2D  1\r\n01A1H  2\r\n01A2D  2\r\n01A2D  3\r\n");
            File.WriteAllBytes(path, original);
            var data = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("CrLf", data.GetType().GetProperty("Endings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(data)!.ToString());
            Equal("12122", string.Concat(data.Records.Select(x => x.Kind)));
            Equal("H  1", data.Records[0].Values[3]); Equal("D  3", data.Records[4].Values[3]);
            Equal(true, original.SequenceEqual(File.ReadAllBytes(path))); Equal(null, data.IncompleteReason);
            using var form = new MultiRecordViewForm();
            Equal(true, form.Text.Contains("FixedDataBuilder v" + typeof(MainForm).Assembly.GetName().Version!.ToString(3)));
            Get<CheckBox>(form, "indentBody").Checked = false;
            Invoke(form, "Populate", definition, data);
            var grid = Get<DataGridView>(form, "grid");
            Equal(6, grid.ColumnCount);
            Equal(true, grid.Columns[0].Frozen); Equal(true, grid.Columns[1].Frozen);
            Equal("行番号", grid[0, 0].Value); Equal("HEAD 見出し", grid[1, 0].Value); Equal("ヘッダー名", grid[5, 0].Value);
            Equal("備考", grid[1, 2].Value); Equal("ヘッダー備考", grid[5, 2].Value);
            var headingStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 0, 1, headingStyle);
            var commentStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 2, 1, commentStyle);
            Equal(Color.FromArgb(204, 232, 204), headingStyle.BackColor);
            Equal(Color.FromArgb(255, 248, 220), commentStyle.BackColor);
            var headStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 3, 2, headStyle);
            var bodyStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 7, 2, bodyStyle);
            Equal(Color.FromArgb(220, 240, 250), headStyle.BackColor);
            Equal(Color.White, bodyStyle.BackColor);
            var bodyNumberStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 7, 0, bodyNumberStyle);
            var bodyKindStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 7, 1, bodyKindStyle);
            Equal(Color.White, bodyNumberStyle.BackColor); Equal(Color.White, bodyKindStyle.BackColor);
            Equal("1", grid[0, 3].Value); Equal("1 HEAD", grid[1, 3].Value);
            Equal("BODY 見出し", grid[1, 4].Value); Equal("明細名", grid[5, 4].Value);
            Equal("明細\r\n備考", grid[5, 6].Value); Equal("2", grid[0, 7].Value);
            Equal("3", grid[0, 10].Value); Equal("4", grid[0, 13].Value); Equal("5", grid[0, 14].Value);
            Equal("HEAD 見出し", grid[1, 8].Value); Equal("BODY 見出し", grid[1, 11].Value);
            Equal(2, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            grid.Columns[2].Width = 217;
            var mode = Get<ComboBox>(form, "commentMode");
            mode.SelectedIndex = 0;
            Equal(217, grid.Columns[2].Width);
            Equal(4, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            Equal("3", grid[0, 11].Value); Equal("5", grid[0, 16].Value);
            mode.SelectedIndex = 1;
            Equal(5, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            mode.SelectedIndex = 3;
            Equal(0, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            Equal("1", grid[0, 2].Value); Equal("5", grid[0, 12].Value);
            mode.SelectedIndex = 2;
            Equal(2, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            var headings = Get<ComboBox>(form, "headingMode");
            headings.SelectedIndex = 1;
            Equal(5, Enumerable.Range(0, grid.RowCount).Count(i => Convert.ToString(grid[1, i].Value)!.EndsWith(" 見出し")));
            headings.SelectedIndex = 2;
            Equal(2, Enumerable.Range(0, grid.RowCount).Count(i => Convert.ToString(grid[1, i].Value)!.EndsWith(" 見出し")));
            Equal(2, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            headings.SelectedIndex = 3;
            Equal(0, Enumerable.Range(0, grid.RowCount).Count(i => Convert.ToString(grid[1, i].Value)!.EndsWith(" 見出し")));
            Equal(2, Enumerable.Range(0, grid.RowCount).Count(i => Equals("備考", grid[1, i].Value)));
            headings.SelectedIndex = 0;
        });
        Test("Indented BODY fields, notes and values stay aligned and toggle safely", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-indent.dat");
            File.WriteAllText(path, "01A1HEAD\r\nXXA2FAIL\r\n01A2NEXT\r\n01A1HEAD\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            using var form = new MultiRecordViewForm(); Invoke(form, "Populate", definition, result);
            var grid = Get<DataGridView>(form, "grid");
            Equal(7, grid.ColumnCount); Equal("1 HEAD", grid[1, 3].Value);
            Equal("BODY 見出し", grid[1, 4].Value); Equal("", grid[2, 4].Value); Equal("区分", grid[3, 4].Value);
            Equal("明細名", grid[6, 4].Value); Equal("明細\r\n備考", grid[6, 6].Value);
            Equal("2 BODY", grid[1, 7].Value); Equal("", grid[2, 7].Value); Equal("XX", grid[3, 7].Value); Equal("FAIL", grid[6, 7].Value);
            Equal("1 HEAD", grid[1, 11].Value);
            var warningStyle = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 7, 3, warningStyle);
            Equal(Color.FromArgb(255, 190, 170), warningStyle.BackColor);
            form.CreateControl(); grid.CreateControl(); grid.CurrentCell = grid[6, 7];
            Equal(true, Get<TextBox>(form, "selectedComment").Text.Contains("明細\r\n備考"));
            grid.Columns[0].Width = 95; grid.Columns[3].Width = 250;
            Get<CheckBox>(form, "indentBody").Checked = false;
            Equal(6, grid.ColumnCount); Equal("区分", grid[2, 4].Value); Equal("FAIL", grid[5, 7].Value);
            Equal(5, grid.CurrentCell!.ColumnIndex); Equal(true, Get<TextBox>(form, "selectedComment").Text.Contains("明細\r\n備考"));
            Equal(95, grid.Columns[0].Width); grid.Columns[2].Width = 210;
            Get<CheckBox>(form, "indentBody").Checked = true;
            Equal(7, grid.ColumnCount); Equal("FAIL", grid[6, 7].Value);
            Equal(6, grid.CurrentCell!.ColumnIndex);
            Equal(95, grid.Columns[0].Width); Equal(250, grid.Columns[3].Width);
            Get<CheckBox>(form, "indentBody").Checked = false;
            Equal(210, grid.Columns[2].Width);
        });
        Test("First-only headings appear HEAD then BODY before all records even when BODY is first", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-body-first.dat");
            File.WriteAllText(path, "01A2BODY\r\n01A1HEAD\r\n01A2NEXT\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            using var form = new MultiRecordViewForm();
            Get<ComboBox>(form, "headingMode").SelectedIndex = 2;
            Invoke(form, "Populate", definition, result);
            var grid = Get<DataGridView>(form, "grid");
            Equal("HEAD 見出し", grid[1, 0].Value); Equal("ヘッダー名", grid[5, 0].Value);
            Equal("備考", grid[1, 2].Value); Equal("ヘッダー備考", grid[5, 2].Value);
            Equal("BODY 見出し", grid[1, 3].Value); Equal("", grid[2, 3].Value); Equal("明細名", grid[6, 3].Value);
            Equal("備考", grid[1, 5].Value); Equal("明細\r\n備考", grid[6, 5].Value);
            Equal("1", grid[0, 6].Value); Equal("2 BODY", grid[1, 6].Value); Equal("BODY", grid[6, 6].Value);
            Equal("2", grid[0, 7].Value); Equal("1 HEAD", grid[1, 7].Value); Equal("HEAD", grid[5, 7].Value);
            Equal("3", grid[0, 8].Value); Equal("2 BODY", grid[1, 8].Value); Equal("NEXT", grid[6, 8].Value);
            var allRows = ((System.Collections.IEnumerable)form.GetType().GetField("rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(form)!).Cast<object>().ToArray();
            bool StartsGroup(int row) => (bool)allRows[row].GetType().GetProperty("GroupStart")!.GetValue(allRows[row])!;
            Equal(false, StartsGroup(0)); Equal(false, StartsGroup(3)); Equal(true, StartsGroup(7));
        });
        Test("Header-detail column widths include the widest heading and every record", () =>
        {
            var fields = new[] { new FieldDefinition(new string('漢', 25), FieldDataType.Text, 1), new FieldDefinition("値", FieldDataType.Text, 1) };
            var layout = new MultiRecordDefinition(fields, fields);
            var data = new MultiRecordReadResult([new(1, '1', ["A", "short"]), new(2, '2', ["B", new string('X', 100) + "  "])], null);
            using var font = new Font("MS Gothic", 10f);
            var measure = typeof(MultiRecordViewForm).GetMethod("MeasureColumnWidths", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            var widths = (int[])measure.Invoke(null, [layout, data, font, 96])!;
            Equal(true, widths[0] > 150); Equal(true, widths[1] > 500);
            var withUnknown = data with { Records = data.Records.Append(new MultiRecord(3, '?', [new string('F', 256)], "不明な区分" )).ToArray() };
            var unknownWidths = (int[])measure.Invoke(null, [layout, withUnknown, font, 96])!;
            Equal(true, widths.SequenceEqual(unknownWidths));
            var workerWidths = Task.Run(() => (int[])measure.Invoke(null, [layout, data, font, 96])!).GetAwaiter().GetResult();
            Equal(true, widths.SequenceEqual(workerWidths));
            var shifted = typeof(MultiRecordViewForm).GetMethod("MeasureColumnWidthsForLayout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            var shiftedWidths = (int[])shifted.Invoke(null, [layout, data, font, 96, true])!;
            Equal(3, shiftedWidths.Length); Equal(true, shiftedWidths[2] > 500);
        });
        Test("Header-detail capture paints data spaces and retains original values", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-capture.dat");
            File.WriteAllText(path, "01A1H  1\r\n");
            var data = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            using var form = new MultiRecordViewForm(); Invoke(form, "Populate", definition, data);
            var grid = Get<DataGridView>(form, "grid"); form.CreateControl(); grid.CreateControl();
            var cols = GridCapturePagination.Paginate(grid.Columns.Cast<DataGridViewColumn>().Select(c => new GridCaptureBand(c.Index, c.Width, false)).ToArray(), 1200)[0];
            var rowPage = GridCapturePagination.Paginate(Enumerable.Range(0, grid.RowCount).Select(i => new GridCaptureBand(i, grid.Rows[i].Height, false)).ToArray(), 1000)[0];
            using var bitmap = ((Task<Bitmap>)Invoke(form, "RenderCaptureAsync", cols, rowPage, "test", CancellationToken.None, null)!).GetAwaiter().GetResult();
            AssertCaptureFrame(bitmap);
            var yellowFound = false;
            for (var y = 0; y < bitmap.Height && !yellowFound; y++)
                for (var x = 0; x < bitmap.Width; x++) if (bitmap.GetPixel(x, y).ToArgb() == Color.FromArgb(255, 250, 205).ToArgb()) { yellowFound = true; break; }
            Equal(true, yellowFound); Equal("H  1", data.Records[0].Values[3]);
            Equal("H  1", grid[5, 3].Value);
        });
        Test("Unknown equal-length record is highlighted and the following record is retained", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-unknown.dat");
            File.WriteAllText(path, "01A1HEAD\r\n01A9FAIL\r\n01A2NEXT\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("1?2", string.Concat(result.Records.Select(x => x.Kind)));
            Equal("303141394641494C", result.Records[1].Values[0]);
            Equal(true, result.Records[1].Warning!.Contains("39")); Equal("NEXT", result.Records[2].Values[3]);
            using var form = new MultiRecordViewForm(); Invoke(form, "Populate", definition, result);
            var grid = Get<DataGridView>(form, "grid"); form.CreateControl(); grid.CreateControl();
            Equal("2", grid[0, 4].Value); Equal("9 不明", grid[1, 4].Value); Equal("不明", grid[2, 4].Value);
            grid.CurrentCell = grid[2, 4];
            Equal(true, Get<TextBox>(form, "selectedComment").Text.Contains("303141394641494C"));
            Equal("2 BODY", grid[1, 8].Value);
        });
        Test("Unknown markers preserve an active HEAD and do not restart BODY headings", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-keep-head.dat");
            File.WriteAllText(path, "1HEAD\r\n20001\r\n3????\r\n20002\r\n20003\r\n20004\r\n20005\r\n20006\r\n86A12\r\n90010\r\n");
            using var view = new MultiRecordViewForm();
            Invoke(view, "SetFiles", extendedPath, path, DefinitionTextEncoding.Auto);
            CompleteCaptureTask((Task)Invoke(view, "LoadRecordsAsync")!);
            var grid = Get<DataGridView>(view, "grid");
            var status = Get<Label>(view, "status").Text;
            Equal(false, status.Contains("親不明"));
            Equal(true, status.Contains("警告 1件"));
            var values = Enumerable.Range(0, grid.RowCount).Where(i => int.TryParse(grid[0,i].Value?.ToString(), out _)).ToArray();
            Equal(10, values.Length);
            Equal(1, Enumerable.Range(0, grid.RowCount).Count(i => Equals("BODY 見出し", grid[1,i].Value)));
            for (var i = 0; i < values.Length; i++)
            {
                Equal(i switch { 0 => "1 HEAD", 2 => "3 不明", 8 => "8 TRAILER", 9 => "9 END", _ => "2 BODY" },
                    grid[1,values[i]].Value);
                var style = new DataGridViewCellStyle();
                Invoke(view, "ApplyRowStyle", values[i], 1, style);
                if (i == 2) Equal(Color.FromArgb(255,235,210), style.BackColor);
                else if (i is >= 3 and <= 7) Equal(Color.White, style.BackColor);
            }
        });
        Test("Missing HEAD warnings survive unknown records, TRAILER and END, and clear at a new HEAD", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-boundaries.dat");
            File.WriteAllText(path, "3????200001AAAA2000181A223????200021BBBB2000390009200041CCCC20005");
            var result = MultiRecordReader.Read(path, extended, 1, RecordSeparatorMode.None, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("?2128?2129212", string.Concat(result.Records.Select(r => r.Kind)));
            Equal("101010", string.Concat(result.Records.Where(r => r.Kind == '2').Select(r => r.Warning is null ? "0" : "1")));
        });
        Test("Invalid numeric fields stay visible with a warning and later records remain available", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-invalid-number.dat");
            File.WriteAllText(path, "01A1HEAD\r\nXXA2FAIL\r\n01A2NEXT\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("122", string.Concat(result.Records.Select(x => x.Kind)));
            Equal("XX", result.Records[1].Values[0]);
            Equal(true, result.Records[1].FieldWarnings![0].Contains("5858"));
            Equal("FAIL", result.Records[1].Values[3]); Equal("NEXT", result.Records[2].Values[3]);
            using var form = new MultiRecordViewForm();
            Invoke(form, "Populate", definition, result);
            var grid = Get<DataGridView>(form, "grid");
            Equal("XX", grid[3, 7].Value); Equal("2", grid[0, 7].Value);
        });
        Test("Invalid packed field shows its raw bytes and later records remain available", () =>
        {
            var packed = new MultiRecordDefinition([new("prefix", FieldDataType.Text, 4), new("packed", FieldDataType.PackedSigned, 1)],
                [new("prefix", FieldDataType.Text, 4), new("packed", FieldDataType.PackedSigned, 1)]);
            var path = Path.Combine(temporaryDirectory, "multi-invalid-packed.dat");
            File.WriteAllBytes(path, [0x30,0x31,0x41,0x31,0x0a,0x0d,0x0a,0x30,0x31,0x41,0x32,0x1c,0x0d,0x0a]);
            var result = MultiRecordReader.Read(path, packed, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("[HEX:0A]", result.Records[0].Values[1]);
            Equal(true, result.Records[0].FieldWarnings!.ContainsKey(1)); Equal(2, result.Records.Count);
        });
        Test("Invalid HEAD values retain warning color while the rest of the record stays blue", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-invalid-head.dat");
            File.WriteAllText(path, "XXA1HEAD\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            using var form = new MultiRecordViewForm(); Invoke(form, "Populate", definition, result);
            var bad = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 3, 2, bad);
            var good = new DataGridViewCellStyle(); Invoke(form, "ApplyRowStyle", 3, 3, good);
            Equal(Color.FromArgb(255, 190, 170), bad.BackColor);
            Equal(Color.FromArgb(220, 240, 250), good.BackColor);
        });
        Test("Blank numeric display fields remain blank instead of being changed to zero", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-blank-number.dat");
            File.WriteAllText(path, "  A1HEAD\r\n");
            var result = MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("  ", result.Records[0].Values[0]);
        });
        Test("Unknown variable-length record stops safely and retains a visible warning", () =>
        {
            var different = definition with { Detail = definition.Detail.Append(new FieldDefinition("追加", FieldDataType.Text, 1)).ToArray() };
            var path = Path.Combine(temporaryDirectory, "multi-unknown-length.dat");
            File.WriteAllText(path, "01A1HEAD01A9FAIL01A2NEXT!");
            var result = MultiRecordReader.Read(path, different, 4, RecordSeparatorMode.None, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal("1?", string.Concat(result.Records.Select(x => x.Kind)));
            Equal(true, result.IncompleteReason!.Contains("中止"));
        });
        Test("Malformed record boundaries fail with a record number", () =>
        {
            var path = Path.Combine(temporaryDirectory, "multi-short.dat"); File.WriteAllText(path, "01A1HEADxx");
            Throws<InvalidDataException>(() => MultiRecordReader.Read(path, definition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis));
            Throws<InvalidDataException>(() => MultiRecordReader.Read(path, definition, 99, RecordSeparatorMode.None, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis));
        });
        Test("Each packed record is consumed by length even if binary bytes contain CR", () =>
        {
            var packed = new MultiRecordDefinition([new("prefix", FieldDataType.Text, 4), new("packed", FieldDataType.PackedSigned, 1)],
                [new("prefix", FieldDataType.Text, 4), new("packed", FieldDataType.PackedSigned, 1)]);
            var path = Path.Combine(temporaryDirectory, "multi-packed.dat");
            File.WriteAllBytes(path, [0x30, 0x31, 0x41, 0x31, 0x0d, 0x0d, 0x0a]);
            var result = MultiRecordReader.Read(path, packed, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
            Equal(1, result.Records.Count); Equal('1', result.Records[0].Kind);
        });
        var realDefinitionPath = Environment.GetEnvironmentVariable("FDB_MULTI_LAYOUT_TEST_DEFINITION");
        var realDataPath = Environment.GetEnvironmentVariable("FDB_MULTI_LAYOUT_TEST_DATA");
        if (!string.IsNullOrWhiteSpace(realDefinitionPath) && !string.IsNullOrWhiteSpace(realDataPath))
        {
            Test("Provided header-detail data stays visible through invalid numeric values", () =>
            {
                var before = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(realDataPath));
                var realDefinition = MultiRecordDefinition.Read(realDefinitionPath).WithNationalEncoding(NationalTextEncoding.ShiftJis);
                var result = MultiRecordReader.Read(realDataPath, realDefinition, 4, RecordSeparatorMode.CrLfOrLf, DataEncodingProfile.ShiftJis, NationalTextEncoding.ShiftJis);
                Equal(151, result.Records.Count); Equal(null, result.IncompleteReason);
                Equal('1', result.Records[143].Kind);
                Equal(true, result.Records[143].FieldWarnings!.Values.Any(x => x.Contains("銀行コード")));
                Equal('?', result.Records[149].Kind);
                using var font = new Font("MS Gothic", 10f);
                var measure = typeof(MultiRecordViewForm).GetMethod("MeasureColumnWidths", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
                var widths = (int[])measure.Invoke(null, [realDefinition, result, font, 96])!;
                Equal(true, widths[0] < 200);
                Equal(true, before.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(realDataPath))));
            });
        }
        _ = repo;
    }
}
