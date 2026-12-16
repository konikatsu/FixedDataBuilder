namespace FixedDataBuilder;

// Collect only actual separators at record boundaries. Quoted CSV fields and binary data may contain CR/LF.
[Flags]
internal enum LineEndings { None = 0, CrLf = 1, Lf = 2, Cr = 4 }

internal static class LineEndingDisplay
{
    public static string Describe(this LineEndings endings) => "改行コード: " + (endings switch
    {
        LineEndings.None => "なし",
        LineEndings.CrLf => "CRLF",
        LineEndings.Lf => "LF",
        LineEndings.Cr => "CR",
        _ => "混在 (" + string.Join("/", Enum.GetValues<LineEndings>()
            .Where(e => e != LineEndings.None && endings.HasFlag(e)).Select(e => e.ToString().ToUpperInvariant())) + ")"
    });

    public static LineEndings FromText(ReadOnlySpan<char> text)
    {
        var result = LineEndings.None;
        int i;
        while ((i = text.IndexOfAny('\r', '\n')) >= 0)
        {
            text = text[i..];
            if (text.StartsWith("\r\n"))
            {
                result |= LineEndings.CrLf;
                text = text[2..];
            }
            else
            {
                result |= text[0] == '\r' ? LineEndings.Cr : LineEndings.Lf;
                text = text[1..];
            }
        }
        return result;
    }
}
