using FixedDataBuilder;

internal static partial class Program
{
    private static void RunMainWindowDefaultsTests(string repo)
    {
        Test("Main window starts in record layout with display-column wrapping enabled", () =>
        {
            using var form = new MainForm();
            Equal(true, Get<ToolStripMenuItem>(form, "recordRowsButton").Checked);
            Equal(false, Get<ToolStripMenuItem>(form, "fieldRowsButton").Checked);
            Equal(true, Get<ToolStripMenuItem>(form, "wrapDisplayButton").Checked);
            var options = Get<DisplayWrapOptions>(form, "displayWrapOptions");
            Equal(true, options.Enabled); Equal(WrapUnit.DisplayColumns, options.Unit);
            var buttons = Descendants(form).OfType<Button>().ToArray();
            Equal("定義を開く...", buttons.Single(b => b.Name == "OpenDefinitionFile").Text);
            Equal("データを開く...", buttons.Single(b => b.Name == "OpenDataFile").Text);
            Equal(false, buttons.Any(b => b.Name == "ReloadDefinition")); Equal(false, buttons.Any(b => b.Name == "ReloadFiles"));
            var file = form.MainMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "ファイル");
            Equal(true, file.DropDownItems.OfType<ToolStripMenuItem>().Any(item => item.ShortcutKeys == Keys.F5));
        });
        Test("Explicit startup layout still overrides the default", () =>
        {
            var definition = Path.Combine(repo, "samples", "csv-import-definition.csv");
            var data = Path.Combine(repo, "samples", "csv-import-data-utf8.csv");
            using var form = new MainForm(["--definition", definition, "--data", data, "--layout", "field"]);
            Equal(true, Get<ToolStripMenuItem>(form, "fieldRowsButton").Checked);
            Equal(false, Get<ToolStripMenuItem>(form, "recordRowsButton").Checked);
            Equal(true, Get<DisplayWrapOptions>(form, "displayWrapOptions").Enabled);
            Equal(true, Get<List<List<string>>>(form, "records").Count > 0);
        });
    }
}
