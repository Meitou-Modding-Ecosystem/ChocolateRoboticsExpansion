using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's answer to the question <paramref name="Question"/>: the chip goes into its limb number <paramref name="Row"/>.
/// </summary>
public sealed record ChooseLimbCommand(long Question, int Row) : SimCommand;

/// <summary>
/// The "which limb?" question (docs/limb-chips.md "Installing"): the simulation asks it when more than one limb could take a clicked chip, the
/// window shows it, and the answer comes back as a <see cref="ChooseLimbCommand"/>. Only the last question can be answered.
/// </summary>
public sealed class LimbChoice : ITickSystem
{
    /// <summary>
    /// The most limbs the window lists.
    /// </summary>
    public const int MostRows = 10;

    /// <summary>
    /// The window's sizes in layout pixels.
    /// </summary>
    const int Width = 560, RowHeight = 40, Margin = 14, Caption = 60;

    /// <summary>
    /// A question: the chip, whose it is, and the limbs with the line shown for each. The window reads only the number, title and lines.
    /// </summary>
    public sealed record Question(long Number, CharacterId Who, ItemInstance Chip, string Code, string Title, IReadOnlyList<ItemInstance> Limbs,
        IReadOnlyList<string> Lines);

    /// <summary>
    /// The question waiting for its answer; set by the simulation, read by the window.
    /// </summary>
    volatile Question? _open;

    /// <summary>
    /// The number of the last question.
    /// </summary>
    long _last;

    /// <summary>
    /// The number of the question whose window was opened last.
    /// </summary>
    long _shown;

    /// <summary>
    /// The question waiting for its answer.
    /// </summary>
    public Question? Open => _open;

    /// <summary>
    /// Adds the windows, one for each number of rows.
    /// </summary>
    public void Add(ModContext c)
    {
        for (int rows = 2; rows <= MostRows; rows++) c.AddWindow(WindowOf(rows), Layout(rows), Bind, e => Answer(c, e));
        c.AddFrame(_ =>
        {
            if (_open is not { } question || question.Number == _shown) return;

            _shown = question.Number;
            Close(c);
            c.Interface.OpenWindow(WindowOf(question.Lines.Count));
        });
        c.AddSystem("limb-choice", _ =>
        {
            _open = null; // nothing of the last world
            return this;
        }, SystemAnchor.End);
    }

    /// <summary>
    /// Asks which of <paramref name="limbs"/> the chip of <paramref name="use"/> goes into.
    /// </summary>
    public void Ask(ItemUse use, string code, IReadOnlyList<(ItemInstance Limb, string Line)> limbs) =>
        _open = new Question(++_last, use.User, use.Item, code, $"Install {LimbChips.NameOf(code)} in:", [.. limbs.Select(l => l.Limb)],
            [.. limbs.Select(l => l.Line)]);

    /// <summary>
    /// Installs the chips of the answered questions.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not ChooseLimbCommand answer || _open is not { } question || answer.Question != question.Number) continue;

            _open = null;
            if (answer.Row < 0 || answer.Row >= question.Limbs.Count || !world.Characters.TryResolveNext(question.Who, out int slot)
                || world.Characters.Cold(slot) is not { Inventory: { } inventory } cold)
                continue;

            // The chip or the limb may have moved while the window was open.
            var limb = question.Limbs[answer.Row];
            if (inventory.All().Contains(question.Chip) && ChipInstall.Targets(cold.Medical, inventory, question.Code).Exists(t => t.Limb == limb))
                ChipInstall.Install(world, inventory, question.Chip, limb, question.Code);
            else
                world.Post($"{cold.Name} can no longer install the {LimbChips.NameOf(question.Code)} chip there");
        }
    }

    /// <summary>
    /// The id of the window with <paramref name="rows"/> rows.
    /// </summary>
    static string WindowOf(int rows) => "which-limb-" + rows.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The name of a row's button.
    /// </summary>
    static string Button(int row) => "Limb" + row.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The window with <paramref name="rows"/> buttons under each other.
    /// </summary>
    public static MyGuiLayout Layout(int rows)
    {
        var buttons = Enumerable.Range(0, rows).Select(row => FormattableString.Invariant(
            $"""<Widget type="Button" skin="Kenshi_Button1" position="{Margin} {Margin + row * RowHeight} {Width - 3 * Margin} {RowHeight - 6}" name="{Button(row)}"><Property key="TextColour" value="0.89 0.86 0.81"/></Widget>"""));
        return MyGuiReader.ParseLayout(FormattableString.Invariant($"""
            <MyGUI type="Layout">
              <Widget type="Window" skin="Kenshi_WindowCX" position="0 0 {Width} {Caption + 2 * Margin + rows * RowHeight}" layer="Window" name="Root">
                <Property key="Caption" value="Which limb?"/>
            """) + string.Concat(buttons) + "</Widget></MyGUI>");
    }

    /// <summary>
    /// Fills the window.
    /// </summary>
    void Bind(UiWindowBind bind)
    {
        if (_open is not { } question) return;

        bind.Bindings.Text["Root"] = question.Title;
        for (int row = 0; row < question.Lines.Count; row++)
        {
            bind.Bindings.Text[Button(row)] = question.Lines[row];
            bind.Bindings.Actions[Button(row)] = "choose";
            bind.Bindings.Disabled.Remove(Button(row)); // every button starts disabled
        }
    }

    /// <summary>
    /// A click on a limb.
    /// </summary>
    void Answer(ModContext c, Meitou.Game.Ui.MyGuiEvent e)
    {
        if (e.Action != "choose" || _open is not { } question) return;

        for (int row = 0; row < question.Lines.Count; row++)
            if (e.Widget == Button(row))
                c.Enqueue(new ChooseLimbCommand(question.Number, row) { Tick = c.Tick });

        Close(c);
    }

    /// <summary>
    /// Closes the window of any number of rows.
    /// </summary>
    static void Close(ModContext c)
    {
        for (int rows = 2; rows <= MostRows; rows++)
            if (c.Interface.IsWindowOpen(WindowOf(rows)))
                c.Interface.CloseWindow(WindowOf(rows));
    }
}
