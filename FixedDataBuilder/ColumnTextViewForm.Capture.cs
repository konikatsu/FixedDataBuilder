namespace FixedDataBuilder;

public sealed partial class ColumnTextViewForm
{
    private readonly Button copyPage = new() { Name = "CopyColumnPage", Text = "このページを画像コピー", AutoSize = true, Enabled = false };
    private readonly Button savePages = new() { Name = "SaveColumnPages", Text = "全ページを画像保存...", AutoSize = true, Enabled = false };

    private readonly Button pasteExcel = new() { Name = "PasteColumnPagesToExcel", Text = "Excelへ貼り付け...", AutoSize = true, Enabled = false };

    private void PasteColumnPages()
    {
        if (layoutPending || document is null || document.Lines.Count == 0) return;
        var map = pageMap;
        var index = pageIndex;
        using var options = new ColumnExcelOptionsForm(index + 1, map.Count);
        if (options.ShowDialog(this) != DialogResult.OK || options.Target is not { } target) return;
        if (layoutPending || map != pageMap || index != pageIndex)
        {
            MessageBox.Show(this, "段組みが変わりました。ページを確認してからもう一度お試しください。");
            return;
        }
        var count = options.AllPages ? map.Count : 1;
        using var progress = new GridCaptureProgressForm(count)
        {
            Text = "段組みビューの画像をExcelへ貼り付け",
            CancelMessage = "中止しています。今回追加した画像を取り消します。"
        };
        Exception? error = null;
        progress.Shown += async (_, _) =>
        {
            try
            {
                await PasteColumnPagesAsync(target, options.AllPages, options.Columns, progress.Token,
                    n => progress.Report(n, $"{target.Workbook} ／ {target.Sheet} ／ {target.Address}"));
            }
            catch (Exception ex) { error = ex; }
            finally { progress.Finish(); }
        };
        progress.ShowDialog(this);
        if (error is OperationCanceledException)
            status.Text = "Excelへの貼り付けを中止しました。今回追加した画像は取り消しました。";
        else if (error is not null)
            MessageBox.Show(this, error.Message, "Excelへの貼り付け", MessageBoxButtons.OK, MessageBoxIcon.Error);
        else
            status.Text = $"{count}枚をExcelへ貼り付けました。ブックを確認して保存してください。";
    }

    private async Task<int> PasteColumnPagesAsync(ExcelCaptureTarget target, bool allPages, int columns,
        CancellationToken token, Action<int> report)
    {
        using var font = (Font)textFont.Clone();
        var capture = Snapshot(font);
        var start = allPages ? 0 : pageIndex;
        var count = allPages ? capture.Map.Count : 1;
        if (count > 10000) throw new InvalidOperationException("画像が10,000枚を超えます。段組みの設定を見直してください。");
        token.ThrowIfCancellationRequested();
        var batch = new ExcelCapturePlacement.Batch(target, columns);
        try
        {
            for (var i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                var path = Path.Combine(Path.GetTempPath(), $"FixedDataBuilder-page-{Guid.NewGuid():N}.png");
                await capture.WritePageAsync(start + i, path, token);
                try
                {
                    token.ThrowIfCancellationRequested();
                    batch.Add(path);
                }
                finally { File.Delete(path); }
                report(batch.Count);
            }
            return batch.Count;
        }
        catch (Exception ex)
        {
            batch.Rollback(ex);
            throw;
        }
    }

    // Render from the immutable page map. Never scroll, resize or repopulate the live grids.
    private sealed record CaptureSnapshot(ColumnTextDocument File, ColumnAdaptivePagination Map,
        Font Font, int RowHeight, int Gutter, int Dpi, string Title, DateTimeOffset Time)
    {
        public Task WritePageAsync(int index, string path, CancellationToken token) =>
            Task.Run(() =>
            {
                using var bitmap = Render(index, token);
                token.ThrowIfCancellationRequested();
                MainForm.WriteGridCaptureImage(bitmap, path);
            }, token);

        public Bitmap Render(int index, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var page = Map[index];
            var width = Enumerable.Range(0, page.Columns).Sum(c => Map.PaneWidth(index, c));
            var height = RowHeight * Math.Min(Map.RowsPerColumn, page.End - page.Start);
            var headerHeight = RowHeight + 4;
            const int banner = 48;
            const int inset = GridCaptureImageLayout.Inset;
            if (width + 2 * inset > GridCaptureImageLayout.MaximumDimension ||
                height > GridCaptureImageLayout.RowLimit(width, banner + headerHeight))
                throw new InvalidOperationException($"{index + 1}ページ目（{page.Start + 1}～{page.End}行）が画像サイズの上限を超えます。文字サイズやウィンドウの高さを小さくしてください。");

            var bitmap = GridCaptureImageLayout.CreateCanvas(width, height, banner + headerHeight, Dpi);
            try
            {
                using var g = Graphics.FromImage(bitmap);
                using var labelFont = new Font(Font.FontFamily, 14, Font.Style, GraphicsUnit.Pixel);
                using var header = new SolidBrush(Color.FromArgb(225, 242, 252));
                const TextFormatFlags flags = LineMeasureFlags | TextFormatFlags.VerticalCenter;
                var top = inset + banner;
                var x = inset;
                TextRenderer.DrawText(g, $"{Title}    {index + 1} / {Map.Count} ページ    {page.Start + 1}～{page.End}行 / 全{File.Lines.Count}行",
                    labelFont, new Rectangle(x, inset, bitmap.Width - 2 * inset, 22), Color.Black, flags);
                TextRenderer.DrawText(g, $"{Time:yyyy-MM-dd HH:mm:ss zzz}    {ColumnTextDocument.EncodingNames[(int)File.Encoding]}    {File.Endings?.Describe()}    {Path.GetFileName(File.Path)}",
                    labelFont, new Rectangle(x, inset + 22, bitmap.Width - 2 * inset, 22), Color.DimGray, flags | TextFormatFlags.EndEllipsis);

                for (var c = 0; c < page.Columns; c++)
                {
                    var first = page.Start + c * Map.RowsPerColumn;
                    var end = Math.Min(page.End, first + Map.RowsPerColumn);
                    var paneWidth = Map.PaneWidth(index, c) - PaneGap;
                    var contentWidth = paneWidth - Gutter;
                    g.FillRectangle(header, x, top, paneWidth, headerHeight);
                    TextRenderer.DrawText(g, "行", Font, new Rectangle(x, top, Gutter, headerHeight), Color.Black, flags);
                    TextRenderer.DrawText(g, $"{first + 1}～{end}行", Font,
                        new Rectangle(x + Gutter, top, contentWidth, headerHeight), Color.Black, flags);
                    for (var line = first; line < end; line++)
                    {
                        token.ThrowIfCancellationRequested();
                        var y = top + headerHeight + (line - first) * RowHeight;
                        TextRenderer.DrawText(g, (line + 1).ToString(), Font, new Rectangle(x, y, Gutter, RowHeight), Color.RoyalBlue, flags);
                        TextRenderer.DrawText(g, File.Lines[line], Font, new Rectangle(x + Gutter, y, contentWidth, RowHeight), Color.Black, flags);
                    }
                    x += paneWidth + PaneGap;
                    if (c + 1 < page.Columns) g.DrawLine(Pens.LightGray, x - 1, top, x - 1, top + headerHeight + height - 1);
                }
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }
    }

    private CaptureSnapshot Snapshot(Font font) => new(document!, pageMap, font, panes[0].RowTemplate.Height,
        panes[0].Columns[0].Width, DeviceDpi, Text, DateTimeOffset.Now);

    private async Task SaveColumnPagesAsync(string directory, CancellationToken token, Action<int, string> report)
    {
        using var font = (Font)textFont.Clone();
        var capture = Snapshot(font);
        for (var index = 0; index < capture.Map.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var page = capture.Map[index];
            var name = $"page_{index + 1:D4}_{page.Start + 1}-{page.End}.png";
            var path = Path.Combine(directory, name);
            await capture.WritePageAsync(index, path, token);
            report(index + 1, path);
        }
    }

    private void CapturePages(bool copy, Action<Image>? clipboardWriter = null)
    {
        if (layoutPending || document is null || document.Lines.Count == 0) return;
        string? directory = null;
        var images = new List<string>();
        try
        {
            if (!copy)
            {
                if (pageMap.Count > 10000) throw new InvalidOperationException("画像が10,000枚を超えます。段組みの設定を見直してください。");
                using var folder = new FolderBrowserDialog
                {
                    Description = $"全{pageMap.Count}ページを1ページずつPNGで保存します。保存先に新しいフォルダーを作成します。",
                    UseDescriptionForTitle = true
                };
                if (folder.ShowDialog(this) != DialogResult.OK || layoutPending) return;
                directory = Path.Combine(folder.SelectedPath, $"段組み_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}");
                Directory.CreateDirectory(directory);
            }

            var index = pageIndex;
            using var progress = new GridCaptureProgressForm(copy ? 1 : pageMap.Count, copying: copy)
            {
                Text = copy ? "段組みビューの画像コピー" : "段組みビューの画像保存"
            };
            Exception? error = null;
            var cancelled = false;
            progress.Shown += async (_, _) =>
            {
                try
                {
                    if (directory is null)
                    {
                        using var font = (Font)textFont.Clone();
                        var capture = Snapshot(font);
                        using var bitmap = await Task.Run(() => capture.Render(index, progress.Token), progress.Token);
                        progress.Token.ThrowIfCancellationRequested();
                        progress.BeginClipboardTransfer();
                        await MainForm.WriteClipboardImageAsync(bitmap, clipboardWriter ?? Clipboard.SetImage);
                    }
                    else
                    {
                        await SaveColumnPagesAsync(directory, progress.Token, (count, path) =>
                        {
                            images.Add(path);
                            progress.Report(count, Path.GetFileName(path));
                        });
                    }
                }
                catch (OperationCanceledException) { cancelled = true; }
                catch (Exception ex) { error = ex; }
                finally { progress.Finish(); }
            };
            progress.ShowDialog(this);
            if (error is not null) throw error;
            status.ForeColor = SystemColors.ControlText;
            status.Text = copy
                ? cancelled ? "画像コピーを中止しました。" : $"{index + 1}ページ目を画像コピーしました。Excelなどに貼り付けできます。"
                : $"{(cancelled ? "中止しました。" : "")}画像を{images.Count}枚保存しました。 {directory}";
            if (images.Count > 0) new CaptureImageCopyForm(images).Show(this);
        }
        catch (Exception ex)
        {
            status.ForeColor = Color.Firebrick;
            status.Text = (copy ? "画像コピー" : "画像保存") + "に失敗しました。 " + ex.Message;
            MessageBox.Show(this, status.Text + (directory is null ? "" : $"\r\n保存済み {images.Count}枚　{directory}"),
                "段組みビュー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
