using System.Text;
using FixedDataBuilder;

internal static partial class Program
{
    private static void RunColumnCaptureTests()
    {
        Test("Column capture preserves page, search, frame, physical rows and offscreen line ends", () =>
        {
            var file = Path.Combine(temporaryDirectory, "段組みサンプル.csv");
            var lines = Enumerable.Range(1, 440).Select(i => $"{i:D4},商品{(i % 4) + 1},  {i * 12:D5}").ToArray();
            lines[2] = "";
            lines[205] = new string(' ', 220) + "END";
            File.WriteAllLines(file, lines, Encoding.Unicode);
            using var form = new ColumnTextViewForm { ClientSize = new Size(920, 540) };
            Equal(false, Get<Button>(form, "copyPage").Enabled);
            Equal(false, Get<Button>(form, "savePages").Enabled);
            form.LoadFile(file);
            ShowColumnViewForTest(form);
            Equal(true, Get<Label>(form, "status").Text.Contains("改行コード: CRLF"));
            Equal(true, Get<Button>(form, "copyPage").Enabled);
            Equal(true, Get<Button>(form, "savePages").Enabled);
            Get<TextBox>(form, "searchBox").Text = "END";
            Invoke(form, "Search", true);
            var map = Get<ColumnAdaptivePagination>(form, "pageMap");
            var page = map.PageForLine(205);
            Equal(true, page > 0 && page < map.Count - 1);
            var pane = Get<List<WheelZoomDataGridView>>(form, "panes")[0];
            var scroll = pane.HorizontalScrollingOffset;
            Bitmap? output = null;
            Invoke(form, "CapturePages", true, new Action<Image>(image => output = new Bitmap(image)));
            using var copied = output!;
            AssertCaptureFrame(copied);
            Equal(true, copied.Width > form.ClientSize.Width);
            var y = 4 + 48 + pane.ColumnHeadersHeight + (205 - map[page].Start) * pane.RowTemplate.Height;
            Equal(true, Enumerable.Range(y, pane.RowTemplate.Height).Any(row =>
                Enumerable.Range(copied.Width - 60, 52).Any(x => copied.GetPixel(x, row).R < 160)));

            var folder = Directory.CreateDirectory(Path.Combine(temporaryDirectory, "pages")).FullName;
            var paths = new List<string>();
            CompleteCaptureTask((Task)Invoke(form, "SaveColumnPagesAsync", folder, CancellationToken.None,
                new Action<int, string>((_, path) => paths.Add(path)))!);
            Equal(map.Count, paths.Count);
            var next = 1;
            for (var i = 0; i < paths.Count; i++)
            {
                Equal($"page_{i + 1:D4}_{next}-{map[i].End}.png", Path.GetFileName(paths[i]));
                next = map[i].End + 1;
                using var image = new Bitmap(paths[i]);
                AssertCaptureFrame(image);
                if (i == page)
                {
                    Equal(copied.Size, image.Size);
                    for (var row = 52; row < image.Height; row += 3)
                    for (var x = 0; x < image.Width; x += 3)
                        Equal(copied.GetPixel(x, row), image.GetPixel(x, row));
                }
            }
            Equal(lines.Length + 1, next);
            Equal(page, Get<int>(form, "pageIndex"));
            Equal(205, Get<ColumnTextMatch>(form, "searchMatch").LineIndex);
            Equal(scroll, pane.HorizontalScrollingOffset);
            Equal(true, lines.SequenceEqual(File.ReadAllLines(file, Encoding.Unicode)));
            var sample = Environment.GetEnvironmentVariable("FDB_COLUMN_CAPTURE_SAMPLE");
            if (!string.IsNullOrEmpty(sample)) File.Copy(paths[0], sample);
        });

        Test("Cancelling all-page column capture leaves the first PNG intact and stops further output", () =>
        {
            var file = Path.Combine(temporaryDirectory, "cancel-column.txt");
            File.WriteAllLines(file, Enumerable.Repeat("abc", 1500));
            using var form = new ColumnTextViewForm();
            form.LoadFile(file);
            ShowColumnViewForTest(form);
            var folder = Directory.CreateDirectory(Path.Combine(temporaryDirectory, "cancel-pages")).FullName;
            using var cancel = new CancellationTokenSource();
            var task = (Task)Invoke(form, "SaveColumnPagesAsync", folder, cancel.Token,
                new Action<int, string>((_, _) => cancel.Cancel()))!;
            Throws<OperationCanceledException>(() => CompleteCaptureTask(task));
            using var image = new Bitmap(Directory.GetFiles(folder).Single());
            AssertCaptureFrame(image);
        });
    }
}
