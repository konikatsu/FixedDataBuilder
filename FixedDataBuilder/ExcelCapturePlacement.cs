using System.Runtime.InteropServices;

namespace FixedDataBuilder;

public sealed record ExcelCaptureTarget(object Application, string Workbook, string Sheet, string Address, int WindowHandle);

public static class ExcelCapturePlacement
{
    private static readonly Guid ExcelClass = new("00024500-0000-0000-C000-000000000046");

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid clsid, IntPtr reserved,
        [MarshalAs(UnmanagedType.IUnknown)] out object activeObject);

    public static ExcelCaptureTarget CurrentTarget()
    {
        try
        {
            var clsid = ExcelClass;
            GetActiveObject(ref clsid, IntPtr.Zero, out var application);
            return ReadTarget(application);
        }
        catch (COMException ex)
        {
            throw new InvalidOperationException("開いているExcelを取得できません。デスクトップ版Excelでブックを開き、セルを選択してください。", ex);
        }
    }

    public static ExcelCaptureTarget ReadTarget(object application)
    {
        try
        {
            dynamic excel = application;
            dynamic selection = excel.Selection;
            // Access Cells to reject selected shapes and chart objects.
            object selectedCells = selection.Cells;
            dynamic cell = excel.ActiveCell;
            dynamic sheet = excel.ActiveSheet;
            dynamic workbook = excel.ActiveWorkbook;
            if (cell is null || sheet is null || workbook is null || selectedCells is null)
                throw new InvalidOperationException("Excelで貼り付け先のセルを選択してください。");
            string address = cell.Address[false, false];
            return new ExcelCaptureTarget(application, (string)workbook.Name, (string)sheet.Name, address, (int)excel.Hwnd);
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or NullReferenceException)
        {
            throw new InvalidOperationException("Excelでワークシートを開き、貼り付け先のセルを選択してください。", ex);
        }
    }

    public static int Insert(ExcelCaptureTarget target, IReadOnlyList<string> imagePaths, int columns)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(imagePaths);
        if (imagePaths.Count == 0) throw new ArgumentException("貼り付ける画像がありません。", nameof(imagePaths));
        if (columns < 1) throw new ArgumentOutOfRangeException(nameof(columns));
        foreach (var path in imagePaths)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("画像ファイルが見つかりません。", path);
            try
            {
                using var image = Image.FromFile(path);
                if (image.Width < 1 || image.Height < 1) throw new InvalidOperationException("画像の大きさが不正です。");
            }
            catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException)
            {
                throw new InvalidOperationException($"画像ファイルを読み込めません: {Path.GetFileName(path)}", ex);
            }
        }

        var batch = new Batch(target, columns);
        try
        {
            foreach (var path in imagePaths) batch.Add(path);
            return batch.Count;
        }
        catch (Exception ex)
        {
            batch.Rollback(ex);
            throw;
        }
    }

    // Excel automation stays on the calling STA. Retain only the shapes needed for rollback.
    internal sealed class Batch
    {
        private readonly ExcelCaptureTarget target;
        private readonly int columns;
        private readonly object shapes;
        private readonly List<object> inserted = new();
        private readonly double startLeft;
        private double left, top, rowHeight;
        public int Count => inserted.Count;

        public Batch(ExcelCaptureTarget target, int columns)
        {
            ArgumentNullException.ThrowIfNull(target);
            if (columns < 1) throw new ArgumentOutOfRangeException(nameof(columns));
            this.target = target;
            this.columns = columns;
            CheckSelection();
            dynamic excel = target.Application;
            dynamic sheet = excel.ActiveSheet;
            if ((bool)sheet.ProtectDrawingObjects)
                throw new InvalidOperationException("シートが保護されているため、画像を貼り付けられません。");
            dynamic cell = excel.ActiveCell;
            shapes = sheet.Shapes;
            startLeft = left = Convert.ToDouble(cell.Left);
            top = Convert.ToDouble(cell.Top);
        }

        private void CheckSelection()
        {
            if (ReadTarget(target.Application) != target)
                throw new InvalidOperationException("Excelの選択先が変わりました。「Excelの選択位置を取得」をもう一度押してください。");
        }

        public void Add(string path)
        {
            CheckSelection();
            const double gap = 8;
            if (Count > 0 && Count % columns == 0)
            {
                left = startLeft;
                top += rowHeight + gap;
                rowHeight = 0;
            }
            // LinkToFile=false and SaveWithDocument=true embed the PNG in the workbook.
            dynamic shape = ((dynamic)shapes).AddPicture(Path.GetFullPath(path), 0, -1,
                (float)left, (float)top, -1f, -1f);
            inserted.Add(shape);
            left += Convert.ToDouble(shape.Width) + gap;
            rowHeight = Math.Max(rowHeight, Convert.ToDouble(shape.Height));
        }

        public void Rollback(Exception cause)
        {
            var remaining = 0;
            foreach (dynamic shape in inserted)
            {
                try { shape.Delete(); }
                catch (Exception) { remaining++; }
            }
            if (remaining > 0)
                throw new InvalidOperationException($"追加済みの画像のうち{remaining}枚を取り消せませんでした。Excelを確認してください。", cause);
        }
    }
}
