using FixedDataBuilder;
using System.Text;

internal static partial class Program
{
    private static void RunFileInfoTests()
    {
        var definition = Path.Combine(temporaryDirectory, "products-definition.csv");
        var path = Path.Combine(temporaryDirectory, "products.csv");
        DefinitionCsvWriter.Write(definition, [new("商品番号", "X(4)"), new("商品名", "X(12)")]);
        string Info(MainForm form) => Get<TextBox>(form, "separatorModeTextBox").Text;
        Test("CSV record endings exclude quoted newlines, including UTF-16/32 and mixed files", () =>
        {
            using var form = new MainForm();
            foreach (var (code, codec) in new (CsvTextEncoding, Encoding)[] {
                (CsvTextEncoding.Utf8, Encoding.UTF8), (CsvTextEncoding.Utf16Le, Encoding.Unicode),
                (CsvTextEncoding.Utf32Le, Encoding.UTF32), (CsvTextEncoding.ShiftJis, Encoding.GetEncoding(932)) })
            foreach (var (source, expected) in new[] { ("1,\"a\nb\"\r\n2,c", "CRLF"), ("1,a\n2,b", "LF"),
                ("1,a\r2,b", "CR"), ("1,a", "なし"), ("1,a\r\n2,b\n3,c\r", "混在 (CRLF/LF/CR)") })
            {
                File.WriteAllText(path, source, codec);
                var data = CsvDefinitionInferer.Analyze(path, code).CreateDefinition(false);
                Invoke(form, "ApplyInferredCsv", path, data);
                Equal(true, Info(form).Contains("改行コード: " + expected + " /"));
            }
        });
        Test("CSV file info ends with header status and keeps all spaces in the data", () =>
        {
            const string value = " 　A B　 ";
            foreach (var header in new[] { true, false })
            {
                File.WriteAllText(path, (header ? "商品番号,商品名\r\n" : "") + $"0001,{value}\r\n");
                using var form = new MainForm(["--definition", definition, "--data", path, "--format", "csv",
                    "--csv-encoding", "utf8", "--csv-header", header ? "present" : "none"]);
                Equal("可変長CSV / UTF-8 / 改行コード: CRLF / " + (header ? "ヘッダーあり" : "ヘッダーなし"), Info(form));
                Equal(value, Get<List<List<string>>>(form, "records")[0][1]);
            }
        });
        Test("Comparison sides, reload and save report the actual file endings", () =>
        {
            File.WriteAllText(path, "0001,果物\n0002,雑貨");
            using var form = new MainForm(["--definition", definition, "--data", path, "--format", "csv", "--csv-encoding", "utf8"]);
            Equal(true, Info(form).Contains("改行コード: LF"));
            File.WriteAllText(path, "0001,書籍\r\n0002,雑貨\n");
            var data = ComparisonDataSet.Load(definition, path, new ComparisonDataProfile(DataFileFormat.Csv));
            using var compare = (VisualComparisonForm)Invoke(form, "CreateVisualComparisonForm")!;
            Invoke(compare, "SetInputDataSet", data);
            Equal(true, Get<Label>(VisualPane(compare, true), "condition").Text.Contains("混在 (CRLF/LF)"));
            Equal(true, Get<Label>(VisualPane(compare, false), "condition").Text.Contains("改行コード: LF"));
            Invoke(form, "ReloadCurrentFilesCore");
            Equal(true, Info(form).Contains("混在 (CRLF/LF)"));
            Invoke(form, "WriteData", path, Invoke(form, "CurrentSaveOptions"));
            Equal(true, Info(form).Contains("改行コード: CRLF"));
            Equal(true, File.ReadAllText(path).EndsWith("\r\n"));
        });
        Test("Fixed length only examines boundaries, even with LF bytes in UTF-32LE", () =>
        {
            var def = Path.Combine(temporaryDirectory, "wide.csv");
            DefinitionCsvWriter.Write(def, [new("文字", "N(1)")]);
            var wide = Encoding.UTF32.GetBytes("上"); // U+4E0A starts with byte 0A
            File.WriteAllBytes(path, [..wide, ..wide]);
            using var form = new MainForm(["--definition", def, "--data", path, "--format", "fixed", "--separator", "none", "--national-encoding", "utf32"]);
            Equal(true, Info(form).Contains("改行コード: なし"));
            File.WriteAllBytes(path, [..Encoding.UTF32.GetBytes("森"),13,10,..Encoding.UTF32.GetBytes("山"),10]);
            Invoke(form, "LoadData", path, RecordSeparatorMode.CrLfOrLf, NationalTextEncoding.Utf32, DataEncodingProfile.ShiftJis);
            Equal(true, Info(form).Contains("混在 (CRLF/LF)"));
        });
        Test("Capture uses three lines, a single footer, and a visible ruler by default", () =>
        {
            File.WriteAllText(path, "0001,りんご\n0002,みかん\n0003,ぶどう\n");
            using var form = new MainForm(["--definition", definition, "--data", path, "--format", "csv", "--csv-encoding", "utf8"]);
            Equal(true, Get<ToolStripMenuItem>(form, "byteRulerButton").Checked);
            Equal(true, Get<int>(form, "recordRulerRowIndex") >= 0);
            Get<TextBox>(form,"definitionPathTextBox").Text = @"C:\テスト\定義\商品マスタ.csv";
            Get<TextBox>(form,"dataPathTextBox").Text = @"C:\テスト\入力\商品データ.csv";
            var layout = (GridCaptureImageLayout)Invoke(form, "BuildClipboardImageLayout")!;
            using var image = (Bitmap)Invoke(form, "RenderGridCapturePage", layout.Columns, layout.Rows,
                "2026-12-16 09:00:00 +09:00  縦 1/1  横 1/1  ページ 1/1")!;
            Equal(layout.Rows.Length + 72, image.Height);
            foreach (var top in new[] {4, 20, 36, image.Height - 20})
                Equal(true, Enumerable.Range(top, 16).Any(y => Enumerable.Range(4, 120).Any(x => image.GetPixel(x,y).R < 180)));
            if (Environment.GetEnvironmentVariable("FDB_FILE_INFO_SAMPLE") is { Length: > 0 } sample)
                image.Save(sample, System.Drawing.Imaging.ImageFormat.Png);
        });
    }
}
