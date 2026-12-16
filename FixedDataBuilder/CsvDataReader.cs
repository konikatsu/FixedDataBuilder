using System.Text;

namespace FixedDataBuilder;

public enum CsvTextEncoding { Utf8 = 0, ShiftJis = 1, StrictShiftJis = 2, Utf16Le = 3, Utf32Le = 4 }

/// <summary>定義の物理項目順に、CSVの各列を画面の値として取り込む。</summary>
public static class CsvDataReader
{
    public static IReadOnlyList<List<string>> Read(string path, IReadOnlyList<FieldDefinition> fields,
        CsvTextEncoding textEncoding = CsvTextEncoding.Utf8, bool hasHeader = false)
    {
        return Read(path, fields, textEncoding, hasHeader, out _);
    }

    internal static IReadOnlyList<List<string>> Read(string path, IReadOnlyList<FieldDefinition> fields,
        CsvTextEncoding textEncoding, bool hasHeader, out LineEndings endings)
    {
        var columnCount = fields.Count(field => !field.IsRedefines);
        if (columnCount == 0) throw new InvalidDataException("定義書に項目がありません。");
        var rows = ParseRows(path, textEncoding, columnCount, hasHeader, out endings);
        return rows.Skip(hasHeader ? 1 : 0).Select(cells =>
        {
            var column = 0;
            // CSV列を持たない数値REDEFINESには、従来の固定長検証で有効な内部初期値を置く。
            return fields.Select(field => field.IsRedefines
                ? field.Type is FieldDataType.PlainNumber or FieldDataType.SignedNumber
                    or FieldDataType.PackedUnsigned or FieldDataType.PackedSigned ? "0" : string.Empty
                : cells[column++]).ToList();
        }).ToList();
    }

    /// <summary>定義を使わず、先頭論理行の列数にそろったCSVを読み込む。全値と空白を保持する。</summary>
    public static IReadOnlyList<List<string>> ReadRows(string path,
        CsvTextEncoding textEncoding = CsvTextEncoding.Utf8)
        => ReadRows(path, textEncoding, out _);

    internal static IReadOnlyList<List<string>> ReadRows(string path, CsvTextEncoding textEncoding, out LineEndings endings)
        => ParseRows(path, textEncoding, null, false, out endings);

    private static IReadOnlyList<List<string>> ParseRows(string path, CsvTextEncoding textEncoding,
        int? expectedColumnCount, bool hasHeader, out LineEndings endings)
    {
        endings = LineEndings.None;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var reader = CsvUnicodeEncoding.OpenReader(path, textEncoding);
        var records = new List<List<string>>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var state = State.Start;
        var started = false;
        var line = 1;
        var recordStartLine = 1;
        var headerRead = false;
        var columnCount = expectedColumnCount;
        string RowLabel() => hasHeader && !headerRead ? "CSV ヘッダー"
            : $"CSV {records.Count + 1 - (headerRead ? 1 : 0)} 行目";

        InvalidDataException Error(string message) =>
            new($"{RowLabel()}（ファイル {line} 行目）: {message}");

        void FinishRecord()
        {
            cells.Add(cell.ToString());
            columnCount ??= cells.Count;
            if (cells.Count != columnCount)
                throw new InvalidDataException($"{RowLabel()}（ファイル {recordStartLine} 行目）: "
                    + $"列数が{(expectedColumnCount.HasValue ? "定義" : "先頭行")}と一致しません。必要 {columnCount} 列 / 実際 {cells.Count} 列。");
            if (hasHeader && !headerRead) headerRead = true;
            records.Add(cells.ToList());
            cells.Clear();
            cell.Clear();
            state = State.Start;
            started = false;
        }

        while (reader.Read() is var value && value >= 0)
        {
            var ch = (char)value;
            if (state == State.Quoted)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { reader.Read(); cell.Append('"'); }
                    else state = State.Closed;
                }
                else
                {
                    cell.Append(ch);
                    if (ch == '\r')
                    {
                        if (reader.Peek() == '\n') { reader.Read(); cell.Append('\n'); }
                        line++;
                    }
                    else if (ch == '\n') line++;
                }
                continue;
            }
            if (ch == ',')
            {
                cells.Add(cell.ToString()); cell.Clear(); state = State.Start; started = true;
            }
            else if (ch is '\r' or '\n')
            {
                FinishRecord();
                if (ch == '\r' && reader.Peek() == '\n')
                {
                    reader.Read();
                    endings |= LineEndings.CrLf;
                }
                else endings |= ch == '\r' ? LineEndings.Cr : LineEndings.Lf;
                line++;
                recordStartLine = line;
            }
            else if (state == State.Closed)
                throw Error("閉じ引用符の後にはカンマまたは改行が必要です。");
            else if (ch == '"')
            {
                if (state != State.Start) throw Error("引用符は列の先頭で使用してください。");
                state = State.Quoted; started = true;
            }
            else
            {
                cell.Append(ch); state = State.Unquoted; started = true;
            }
        }
        if (state == State.Quoted) throw Error("引用符が閉じられていません。");
        if (started || cells.Count > 0) FinishRecord();
        if (records.Count == (headerRead ? 1 : 0)) throw new InvalidDataException(hasHeader && headerRead
            ? "CSVヘッダーの後にデータ行がありません。" : "CSVデータに行がありません。");
        return records;
    }

    private enum State { Start, Unquoted, Quoted, Closed }
}
