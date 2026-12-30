using GutenStructure.Localisation;
using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A click in the limb window <paramref name="View"/>: slot <paramref name="Slot"/> of limb <paramref name="Row"/>, the next person when the row is
/// <see cref="LimbConsole.NextRow"/>, or the window closed when it is <see cref="LimbConsole.ClosedRow"/>.
/// </summary>
public sealed record LimbSlotCommand(long View, int Row, int Slot) : SimCommand;

/// <summary>
/// The limb customization window (docs/limb-bench.md): one person's limbs under each other, each with its chip slots as buttons. The simulation
/// says what it shows to the seat that ordered it, the snapshot carries it to that seat's game (docs/multiplayer.md), and a click comes back as a
/// <see cref="LimbSlotCommand"/> from that seat; only a seat's last view can be clicked.
/// </summary>
public sealed class LimbConsole : ISnapshotSource
{
    /// <summary>
    /// The most limbs the window lists.
    /// </summary>
    public const int MostRows = 8;

    /// <summary>
    /// The row of a click on the button for the next person, and of a window the player closed.
    /// </summary>
    public const int NextRow = -1, ClosedRow = -2;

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
    /// What the window shows to seat <paramref name="Seat"/>: all the window reads.
    /// </summary>
    public sealed record View(int Seat, long Number, string Title, string Help, IReadOnlyList<Row> Rows, bool More);

    /// <summary>
    /// The windows open on every seat, published with each snapshot.
    /// </summary>
    public sealed record Views(IReadOnlyList<View> All)
    {
        /// <summary>
        /// The window of seat <paramref name="seat"/>, the viewer's; null for none.
        /// </summary>
        public View? For(int seat) => All.FirstOrDefault(v => v.Seat == seat);
    }

    /// <summary>
    /// A view with what the simulation does with a click; the simulation's own.
    /// </summary>
    sealed record Open(View View, Action<World, int, int> Pick, Action<World> Next);

    /// <summary>
    /// The window shown to each seat; the simulation's thread only.
    /// </summary>
    readonly Dictionary<int, Open> _open = [];

    /// <summary>
    /// The views published last; null once something changed.
    /// </summary>
    Views? _published;

    /// <summary>
    /// The number of the last view.
    /// </summary>
    long _last;

    /// <summary>
    /// The view the window of this game shows, from the snapshot of the last frame.
    /// </summary>
    volatile View? _shownView;

    /// <summary>
    /// The number of the view whose window was opened last; 0 for none.
    /// </summary>
    long _shown;

    /// <summary>
    /// Whether that window has been seen open.
    /// </summary>
    bool _seen;

    /// <summary>
    /// What the window of seat <paramref name="seat"/> shows; null for none.
    /// </summary>
    public View? OpenFor(int seat) => _open.TryGetValue(seat, out var open) ? open.View : null;

    /// <summary>
    /// Adds the windows, for each number of limbs one with and one without the button for the next person.
    /// </summary>
    public void Add(ModContext c)
    {
        foreach (var (rows, more) in Windows()) c.AddWindow(WindowOf(rows, more), Layout(rows, more), Bind, e => Click(c, e));
        c.AddFrame(frame => Frame(c, frame.Snapshot.Extra<Views>()?.For(frame.Snapshot.Viewer.SeatId)));
        c.AddSystem("limb-console", _ =>
        {
            _open.Clear(); // nothing of the last world
            _published = null;
            return this;
        }, SystemAnchor.End);
    }

    /// <summary>
    /// Opens, keeps or closes this game's window for <paramref name="view"/>, the viewer's; the host's thread.
    /// </summary>
    void Frame(ModContext c, View? view)
    {
        _shownView = view;
        if ((view?.Number ?? 0) == _shown)
        {
            // Closed by the player: the simulation forgets it, and nothing may open it again but a new order.
            if (view is null) return;
            if (c.Interface.IsWindowOpen(WindowOf(view.Rows.Count, view.More))) _seen = true;
            else if (_seen)
            {
                _seen = false;
                c.Enqueue(new LimbSlotCommand(view.Number, ClosedRow, 0) { Tick = c.Tick });
            }

            return;
        }

        _seen = false;
        _shown = view?.Number ?? 0;
        Close(c);
        if (view is not null) c.Interface.OpenWindow(WindowOf(view.Rows.Count, view.More));
    }

    /// <summary>
    /// Shows <paramref name="rows"/> (1 to <see cref="MostRows"/>) to <paramref name="seat"/>; <paramref name="pick"/> gets the limb's and the slot's
    /// number of a click, and <paramref name="next"/> is the button for the next person, there with <paramref name="more"/>. Both run in a serial
    /// step. Returns the view's number.
    /// </summary>
    public long Show(int seat, string title, string help, IReadOnlyList<Row> rows, bool more, Action<World, int, int> pick, Action<World> next)
    {
        var view = new View(seat, ++_last, title, help, rows, more);
        _open[seat] = new Open(view, pick, next);
        _published = null;
        return view.Number;
    }

    /// <summary>
    /// Does what was clicked, on the window of the seat that clicked.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not LimbSlotCommand click || !_open.TryGetValue(click.Seat, out var open) || click.View != open.View.Number) continue;

            _open.Remove(click.Seat);
            _published = null;
            var view = open.View;
            if (click.Row == NextRow) open.Next(world);
            else if (click.Row >= 0 && click.Row < view.Rows.Count && click.Slot is >= 0 and < LimbChips.PerLimb)
                open.Pick(world, click.Row, click.Slot);
        }
    }

    public object? Publish(World world)
    {
        if (_open.Count == 0) return null;

        return _published ??= new Views([.. _open.OrderBy(o => o.Key).Select(o => o.Value.View)]);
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
        if (_shownView is not { } view) return;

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
        if (e.Action != "click" || _shownView is not { } view) return;

        if (e.Widget == NextButton) c.Enqueue(new LimbSlotCommand(view.Number, NextRow, 0) { Tick = c.Tick });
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
