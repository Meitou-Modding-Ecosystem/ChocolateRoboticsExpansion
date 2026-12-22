using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's answer to the question <paramref name="Question"/>: its line number <paramref name="Row"/>.
/// </summary>
public sealed record ChooseLimbCommand(long Question, int Row) : SimCommand;

/// <summary>
/// The window that asks the player to pick a line: which limb a chip goes into (docs/limb-chips.md "Installing"), what happens to a
/// slot at the limb bench (docs/limb-bench.md). The simulation asks, the window shows it, and the answer comes back as a <see cref="ChooseLimbCommand"/>. Only the last
/// question can be answered.
/// </summary>
public sealed class LimbChoice : ITickSystem
{
    /// <summary>
    /// The most lines the window lists.
    /// </summary>
    public const int MostRows = 10;

    /// <summary>
    /// The window's sizes in layout pixels.
    /// </summary>
    const int Width = 560, RowHeight = 40, Margin = 14, Caption = 60;

    /// <summary>
    /// A question: its title, its lines, and what the simulation does with the line picked. The window reads only the number, title and lines.
    /// </summary>
    public sealed record Question(long Number, string Title, IReadOnlyList<string> Lines, Action<World, int> Pick);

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
        for (int rows = 1; rows <= MostRows; rows++) c.AddWindow(WindowOf(rows), Layout(rows), Bind, e => Answer(c, e));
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
    /// Asks for one of <paramref name="lines"/> (1 to <see cref="MostRows"/>); <paramref name="pick"/> gets its number, in a serial step.
    /// </summary>
    public void Ask(string title, IReadOnlyList<string> lines, Action<World, int> pick) => _open = new Question(++_last, title, lines, pick);

    /// <summary>
    /// Does what was picked.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not ChooseLimbCommand answer || _open is not { } question || answer.Question != question.Number) continue;

            _open = null;
            if (answer.Row >= 0 && answer.Row < question.Lines.Count) question.Pick(world, answer.Row);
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
                <Property key="Caption" value="Choose"/>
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
    /// A click on a line.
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
        for (int rows = 1; rows <= MostRows; rows++)
            if (c.Interface.IsWindowOpen(WindowOf(rows)))
                c.Interface.CloseWindow(WindowOf(rows));
    }
}
