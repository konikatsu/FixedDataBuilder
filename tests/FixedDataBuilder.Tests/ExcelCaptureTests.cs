using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FixedDataBuilder;

internal static partial class Program
{
    private static void RunExcelCaptureTests()
    {
        Test("Excel embeds saved images and unsaved column pages, checks selection and rolls back on cancellation", () =>
        {
            var otherExcelInstances = System.Diagnostics.Process.GetProcessesByName("EXCEL");
            var hadExistingExcel = otherExcelInstances.Length > 0;
            foreach (var process in otherExcelInstances) process.Dispose();
            var excelType = Type.GetTypeFromProgID("Excel.Application")
                ?? throw new InvalidOperationException("Desktop Excel is not registered.");
            dynamic excel = Activator.CreateInstance(excelType)!;
            dynamic? book = null;
            try
            {
                excel.Visible = false;
                excel.DisplayAlerts = false;
                book = excel.Workbooks.Add();
                dynamic sheet = book.Worksheets[1];
                sheet.Activate();
                sheet.Range["C5"].Select();
                var target = ExcelCapturePlacement.ReadTarget((object)excel);
                Equal("C5", target.Address);
                if (!hadExistingExcel) Equal(target.WindowHandle, ExcelCapturePlacement.CurrentTarget().WindowHandle);
                var paths = new List<string>();
                for (var i = 0; i < 5; i++)
                {
                    var path = Path.Combine(temporaryDirectory, $"evidence-{i}.png");
                    using var image = new Bitmap(100 + i * 10, 50 + i * 7);
                    image.Save(path, ImageFormat.Png);
                    paths.Add(path);
                }
                Equal(5, ExcelCapturePlacement.Insert(target, paths, 3));
                Equal(5, (int)sheet.Shapes.Count);
                dynamic first = sheet.Shapes.Item(1);
                dynamic second = sheet.Shapes.Item(2);
                dynamic third = sheet.Shapes.Item(3);
                dynamic fourth = sheet.Shapes.Item(4);
                // Excel rounds drawing coordinates at some DPI settings. Verify the cell as well.
                Equal("C5", (string)first.TopLeftCell.Address[false, false]);
                Equal(true, Math.Abs(Convert.ToDouble(first.Left) - Convert.ToDouble(sheet.Range["C5"].Left)) < 0.5);
                Equal(true, Math.Abs(Convert.ToDouble(first.Top) - Convert.ToDouble(sheet.Range["C5"].Top)) < 0.5);
                Equal(true, Convert.ToDouble(second.Left) >= Convert.ToDouble(first.Left) + Convert.ToDouble(first.Width));
                Equal(true, Convert.ToDouble(third.Left) >= Convert.ToDouble(second.Left) + Convert.ToDouble(second.Width));
                Equal(true, Math.Abs(Convert.ToDouble(fourth.Left) - Convert.ToDouble(first.Left)) < 0.1);
                Equal(true, Convert.ToDouble(fourth.Top) >= Convert.ToDouble(third.Top) + Convert.ToDouble(third.Height));
                var invalidImage = Path.Combine(temporaryDirectory, "invalid-evidence.png");
                File.WriteAllText(invalidImage, "not an image");
                Throws<InvalidOperationException>(() =>
                    ExcelCapturePlacement.Insert(target, [paths[0], invalidImage], 3));
                Equal(5, (int)sheet.Shapes.Count);
                sheet.Range["D5"].Select();
                Throws<InvalidOperationException>(() => ExcelCapturePlacement.Insert(target, paths, 3));
                Equal(5, (int)sheet.Shapes.Count);
                var pathXlsx = Path.Combine(temporaryDirectory, "evidence-test.xlsx");
                book.SaveAs(pathXlsx, 51);
                book.Close(false);
                book = null;
                foreach (var path in paths) File.Delete(path);
                book = excel.Workbooks.Open(pathXlsx);
                Equal(5, (int)book.Worksheets[1].Shapes.Count);
                book.Close(false);
                book = null;
                book = excel.Workbooks.Add();
                sheet = book.Worksheets[1];
                sheet.Activate();
                sheet.Range["C5"].Select();
                var destination = ExcelCapturePlacement.ReadTarget((object)excel);
                var file = Path.Combine(temporaryDirectory, "column-excel.csv");
                File.WriteAllLines(file, Enumerable.Range(1, 430).Select(n => $"{n:D4},列のテスト,0123456789"));
                using var view = new ColumnTextViewForm { ClientSize = new Size(920, 540) };
                view.LoadFile(file);
                ShowColumnViewForTest(view);
                var pages = Get<ColumnAdaptivePagination>(view, "pageMap").Count;
                Equal(true, pages >= 3);
                Invoke(view, "MovePage", 1);
                var before = Directory.GetFiles(Path.GetTempPath(), "FixedDataBuilder-page-*.png");
                int Paste(bool all, int columns, CancellationToken token, Action<int> report)
                {
                    var task = (Task<int>)Invoke(view, "PasteColumnPagesAsync", destination, all, columns, token, report)!;
                    CompleteCaptureTask(task);
                    return task.Result;
                }
                Equal(1, Paste(false, 1, CancellationToken.None, n => Equal(1, n)));
                Equal(1, (int)sheet.Shapes.Count);
                Equal("C5", (string)sheet.Shapes.Item(1).TopLeftCell.Address[false, false]);
                using var cancel = new CancellationTokenSource();
                Throws<OperationCanceledException>(() => Paste(true, 1, cancel.Token, _ => cancel.Cancel()));
                Equal(1, (int)sheet.Shapes.Count);
                Throws<InvalidOperationException>(() => Paste(true, 1, CancellationToken.None, _ => sheet.Range["D5"].Select()));
                Equal(1, (int)sheet.Shapes.Count);
                sheet.Range["C50"].Select();
                destination = ExcelCapturePlacement.ReadTarget((object)excel);
                var progress = new List<int>();
                Equal(pages, Paste(true, 2, CancellationToken.None, progress.Add));
                Equal(true, Enumerable.Range(1, pages).SequenceEqual(progress));
                Equal(1, Get<int>(view, "pageIndex"));
                Equal(0, Directory.GetFiles(Path.GetTempPath(), "FixedDataBuilder-page-*.png").Except(before).Count());
                var columnsXlsx = Path.Combine(temporaryDirectory, "column-excel.xlsx");
                book.SaveAs(columnsXlsx, 51);
                book.Close(false);
                book = null;
                book = excel.Workbooks.Open(columnsXlsx);
                sheet = book.Worksheets[1];
                Equal(1 + pages, (int)sheet.Shapes.Count);
                first = sheet.Shapes.Item(2);
                second = sheet.Shapes.Item(3);
                third = sheet.Shapes.Item(4);
                Equal("C50", (string)first.TopLeftCell.Address[false, false]);
                Equal(true, Convert.ToDouble(second.Left) >= Convert.ToDouble(first.Left) + Convert.ToDouble(first.Width));
                Equal(true, Math.Abs(Convert.ToDouble(third.Left) - Convert.ToDouble(first.Left)) < 0.1);
                Equal(true, Convert.ToDouble(third.Top) >= Convert.ToDouble(first.Top) + Convert.ToDouble(first.Height));
            }
            finally
            {
                if (book is not null) book.Close(false);
                excel.Quit();
                Marshal.FinalReleaseComObject((object)excel);
            }
        });
    }
}
