namespace FixedDataBuilder;

internal static class CaptureFileInfo
{
    private const int LineHeight = 16;
    public const int HeaderHeight = 3 * LineHeight;
    public const int FooterHeight = 16;

    public static void Draw(Graphics graphics, Size size, string definition, string data, string format, string footer)
    {
        const int inset = GridCaptureImageLayout.Inset;
        using var font = new Font("MS UI Gothic", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
            | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.VerticalCenter;
        void DrawLine(string text, int y, int height, bool path = false, bool bottom = false)
        {
            var bounds = new Rectangle(inset, y, size.Width - 2 * inset, height);
            TextRenderer.DrawText(graphics, text, font, bounds, bottom ? Color.DimGray : Color.Black,
                flags | (path ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis));
        }
        DrawLine("定義: " + definition, inset, LineHeight, path: true);
        DrawLine("データ: " + data, inset + LineHeight, LineHeight, path: true);
        DrawLine(format, inset + 2 * LineHeight, LineHeight);
        DrawLine(footer, size.Height - inset - FooterHeight, FooterHeight, bottom: true);
    }
}
