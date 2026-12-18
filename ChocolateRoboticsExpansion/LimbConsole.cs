using GutenStructure.Localisation;
using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A click in the limb window <paramref name="View"/>: slot <paramref name="Slot"/> of limb <paramref name="Row"/>, or the next person when the row is
/// negative.
/// </summary>
public sealed record LimbSlotCommand(long View, int Row, int Slot) : SimCommand;

/// <summary>
/// The limb customization window (docs/limb-bench.md): one person's limbs under each other, each with its chip slots as buttons. The simulation
/// says what it shows, and a click comes back as a <see cref="LimbSlotCommand"/>; only the last view can be clicked.
/// </summary>
public sealed class LimbConsole : ITickSystem
{
    /// <summary>
    /// The most limbs the window lists.
    /// </summary>
    public const int MostRows = 8;

    /// <summary>
    /// The window's sizes in layout pixels.
    /// </summary>
    const int Width = 860, RowHeight = 40, Margin = 14, Caption = 60, LabelWidth = 390, SlotWidth = 206;

    /// <summary>
    /// The name of the line of help and of the button for the next person.
    /// </summary>
    const string HelpText = "Help", NextButton = "Next";

    /// <summary>
    /// A limb's line: what it is, and the names of its chips.
    /// </summary>
    public sealed record Row(string Limb, IReadOnlyList<string> Chips);

    /// <summary>
    /// What the window shows, and what the simulation does with a click. The window reads only the texts.
    /// </summary>
    public sealed record View(long Number, string Title, string Help, IReadOnlyList<Row> Rows, bool More, Action<World, int, int> Pick, Action<World> Next);

    /// <summary>
    /// What the window shows; set by the simulation, read by the window. Null after a click, until the simulation shows something again.
    /// </summary>
    volatile View? _open;

    /// <summary>
    /// The number of the last view.
    /// </summary>
    long _last;

    /// <summary>
    /// The number of the view whose window was opened last; 0 for none.
    /// </summary>
    long _shown;

    /// <summary>
    /// Whether that window has been seen open.
    /// </summary>
    bool _seen;

    /// <summary>
    /// What the window shows.
    /// </summary>
    public View? Open => _open;

    /// <summary>
    /// Adds the windows, for each number of limbs one with and one without the button for the next person.
    /// </summary>
    public void Add(ModContext c)
    {
        foreach (var (rows, more) in Windows()) c.AddWindow(WindowOf(rows, more), Layout(rows, more), Bind, e => Click(c, e));
        c.AddFrame(_ =>
        {
            var view = _open;
            if ((view?.Number ?? 0) == _shown)
            {
                // Closed by the player: nothing may open it again but a new order.
                if (view is null) return;
                if (c.Interface.IsWindowOpen(WindowOf(view.Rows.Count, view.More))) _seen = true;
                else if (_seen) Interlocked.CompareExchange(ref _open, null, view);
                return;
            }

            _seen = false;
            _shown = view?.Number ?? 0;
            Close(c);
            if (view is not null) c.Interface.OpenWindow(WindowOf(view.Rows.Count, view.More));
        });
        c.AddSystem("limb-console", _ =>
        {
            _open = null; // nothing of the last world
            return this;
        }, SystemAnchor.End);
    }

    /// <summary>
    /// Shows <paramref name="rows"/> (1 to <see cref="MostRows"/>); <paramref name="pick"/> gets the limb's and the slot's number of a click, and
    /// <paramref name="next"/> is the button for the next person, there with <paramref name="more"/>. Both run in a serial step.
    /// </summary>
    public void Show(string title, string help, IReadOnlyList<Row> rows, bool more, Action<World, int, int> pick, Action<World> next) =>
        _open = new View(++_last, title, help, rows, more, pick, next);

    /// <summary>
    /// Does what was clicked.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not LimbSlotCommand click || _open is not { } view || click.View != view.Number) continue;

            _open = null;
            if (click.Row < 0) view.Next(world);
            else if (click.Row < view.Rows.Count && click.Slot is >= 0 and < LimbChips.PerLimb) view.Pick(world, click.Row, click.Slot);
        }
    }

    /// <summary>
    /// Every window there is.
    /// </summary>
    static IEnumerable<(int Rows, bool More)> Windows() => Enumerable.Range(1, MostRows).SelectMany(rows => new[] { (rows, false), (rows, true) });

    /// <summary>
    /// The id of the window with <paramref name="rows"/> limbs, with or without the button for the next person.
    /// </summary>
    static string WindowOf(int rows, bool more) => "customize-limbs-" + rows.ToString(CultureInfo.InvariantCulture) + (more ? "-more" : "");

    /// <summary>
    /// The name of a limb's text.
    /// </summary>
    static string Label(int row) => "Limb" + row.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The name of a slot's button.
    /// </summary>
    static string Button(int row, int slot) => FormattableString.Invariant($"Slot{row}_{slot}");

    /// <summary>
    /// The window with <paramref name="rows"/> limbs, with or without the button for the next person.
    /// </summary>
    public static MyGuiLayout Layout(int rows, bool more)
    {
        int height = Caption + 2 * Margin + (rows + (more ? 2 : 1)) * RowHeight;
        var lines = Enumerable.Range(0, rows).Select(row =>
        {
            int top = Margin + (row + 1) * RowHeight;
            return Text(Label(row), Margin, top, LabelWidth)
                + string.Concat(Enumerable.Range(0, LimbChips.PerLimb)
                    .Select(slot => ButtonAt(Button(row, slot), Margin + LabelWidth + slot * SlotWidth, top)));
        });
        return MyGuiReader.ParseLayout(FormattableString.Invariant($"""
            <MyGUI type="Layout">
              <Widget type="Window" skin="Kenshi_WindowCX" position="0 0 {Width} {height}" layer="Window" name="Root">
                <Property key="Caption" value="{System.Security.SecurityElement.Escape(ModText.Get("Customize Limbs"))}"/>
            """) + Text(HelpText, Margin, Margin, Width - 3 * Margin) + string.Concat(lines)
            + (more ? ButtonAt(NextButton, Margin + LabelWidth + SlotWidth, Margin + (rows + 1) * RowHeight) : "") + "</Widget></MyGUI>");
    }

    /// <summary>
    /// A line of text.
    /// </summary>
    static string Text(string name, int x, int y, int width) => FormattableString.Invariant(
        $"""<Widget type="TextBox" skin="Kenshi_TextboxStandardText" position="{x} {y} {width} {RowHeight - 6}" name="{name}"><Property key="TextAlign" value="Left VCenter"/><Property key="TextColour" value="0.89 0.86 0.81"/></Widget>""");

    /// <summary>
    /// A button, as wide as a slot.
    /// </summary>
    static string ButtonAt(string name, int x, int y) => FormattableString.Invariant(
        $"""<Widget type="Button" skin="Kenshi_Button1" position="{x} {y} {SlotWidth - 6} {RowHeight - 6}" name="{name}"><Property key="TextColour" value="0.89 0.86 0.81"/></Widget>""");

    /// <summary>
    /// Fills the window.
    /// </summary>
    void Bind(UiWindowBind bind)
    {
        if (_open is not { } view) return;

        bind.Bindings.Text["Root"] = view.Title;
        bind.Bindings.Text[HelpText] = view.Help;
        for (int row = 0; row < view.Rows.Count; row++)
        {
            bind.Bindings.Text[Label(row)] = view.Rows[row].Limb;
            for (int slot = 0; slot < LimbChips.PerLimb; slot++)
                Enable(bind, Button(row, slot), slot < view.Rows[row].Chips.Count ? view.Rows[row].Chips[slot] : ModText.Get("Empty slot"));
        }

        if (view.More) Enable(bind, NextButton, ModText.Get("Next person"));
    }

    /// <summary>
    /// Gives a button its text and its click; every button starts disabled.
    /// </summary>
    static void Enable(UiWindowBind bind, string button, string text)
    {
        bind.Bindings.Text[button] = text;
        bind.Bindings.Actions[button] = "click";
        bind.Bindings.Disabled.Remove(button);
    }

    /// <summary>
    /// A click on a button.
    /// </summary>
    void Click(ModContext c, Meitou.Game.Ui.MyGuiEvent e)
    {
        if (e.Action != "click" || _open is not { } view) return;

        if (e.Widget == NextButton) c.Enqueue(new LimbSlotCommand(view.Number, -1, 0) { Tick = c.Tick });
        for (int row = 0; row < view.Rows.Count; row++)
            for (int slot = 0; slot < LimbChips.PerLimb; slot++)
                if (e.Widget == Button(row, slot))
                    c.Enqueue(new LimbSlotCommand(view.Number, row, slot) { Tick = c.Tick });
    }

    /// <summary>
    /// Closes the window of any number of limbs.
    /// </summary>
    static void Close(ModContext c)
    {
        foreach (var (rows, more) in Windows())
            if (c.Interface.IsWindowOpen(WindowOf(rows, more)))
                c.Interface.CloseWindow(WindowOf(rows, more));
    }
}
