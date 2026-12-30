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
/// The window that asks the player to pick a line: which limb a chip goes into (docs/limb-chips.md "Installing"), what happens to a slot at the
/// limb bench (docs/limb-bench.md). The simulation asks one seat, or every seat of a faction when it does not know which seat acted (a chip used
/// from an inventory); the snapshot carries the question to those seats' games (docs/multiplayer.md), and the answer comes back as a
/// <see cref="ChooseLimbCommand"/>. Only the last question to a seat or faction can be answered, and only from a seat it was asked of.
/// </summary>
public sealed class LimbChoice : ISnapshotSource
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
    /// A question: who it is asked of (seat <paramref name="Seat"/>, or with a negative seat every seat of faction <paramref name="Faction"/>), its
    /// title and its lines. All the window reads.
    /// </summary>
    public sealed record Question(long Number, int Seat, int Faction, string Title, IReadOnlyList<string> Lines)
    {
        /// <summary>
        /// Whether the question is asked of seat <paramref name="seat"/>, which plays <paramref name="faction"/>.
        /// </summary>
        public bool AskedOf(int seat, int faction) => Seat >= 0 ? Seat == seat : Faction >= 0 && Faction == faction;
    }

    /// <summary>
    /// The questions waiting for an answer, published with each snapshot.
    /// </summary>
    public sealed record Questions(IReadOnlyList<Question> All)
    {
        /// <summary>
        /// The question the viewer, seat <paramref name="seat"/> of <paramref name="faction"/>, answers: its seat's own first, then its faction's.
        /// </summary>
        public Question? For(int seat, int faction) =>
            All.FirstOrDefault(q => q.Seat >= 0 && q.AskedOf(seat, faction)) ?? All.FirstOrDefault(q => q.AskedOf(seat, faction));
    }

    /// <summary>
    /// A question with what the simulation does with the line picked; the simulation's own.
    /// </summary>
    sealed record Asked(Question Question, Action<World, int> Pick);

    /// <summary>
    /// The questions waiting for their answers, one for each seat or faction; the simulation's thread only.
    /// </summary>
    readonly List<Asked> _open = [];

    /// <summary>
    /// The questions published last; null once something changed.
    /// </summary>
    Questions? _published;

    /// <summary>
    /// The number of the last question.
    /// </summary>
    long _last;

    /// <summary>
    /// The question this game's window shows, from the snapshot of the last frame.
    /// </summary>
    volatile Question? _shownQuestion;

    /// <summary>
    /// The number of the question whose window was opened last; 0 for none.
    /// </summary>
    long _shown;

    /// <summary>
    /// The question waiting for seat <paramref name="seat"/>, which plays <paramref name="faction"/>; null for none.
    /// </summary>
    public Question? OpenFor(int seat, int faction) => new Questions([.. _open.Select(a => a.Question)]).For(seat, faction);

    /// <summary>
    /// Adds the windows, one for each number of rows.
    /// </summary>
    public void Add(ModContext c)
    {
        for (int rows = 1; rows <= MostRows; rows++) c.AddWindow(WindowOf(rows), Layout(rows), Bind, e => Answer(c, e));
        c.AddFrame(frame => Frame(c, frame.Snapshot.Extra<Questions>()?.For(frame.Snapshot.Viewer.SeatId, frame.Snapshot.Viewer.Faction)));
        c.AddSystem("limb-choice", _ =>
        {
            _open.Clear(); // nothing of the last world
            _published = null;
            return this;
        }, SystemAnchor.End);
    }

    /// <summary>
    /// Opens this game's window on a new question for the viewer, and closes it once the question is gone (answered on another seat of the
    /// faction); the host's thread.
    /// </summary>
    void Frame(ModContext c, Question? question)
    {
        _shownQuestion = question;
        if ((question?.Number ?? 0) == _shown) return;

        _shown = question?.Number ?? 0;
        Close(c);
        if (question is not null) c.Interface.OpenWindow(WindowOf(question.Lines.Count));
    }

    /// <summary>
    /// Asks seat <paramref name="seat"/>, or with a negative seat every seat of <paramref name="faction"/>, for one of <paramref name="lines"/>
    /// (1 to <see cref="MostRows"/>); <paramref name="pick"/> gets its number, in a serial step. It replaces the last question to them.
    /// </summary>
    public void Ask(int seat, int faction, string title, IReadOnlyList<string> lines, Action<World, int> pick)
    {
        _open.RemoveAll(a => a.Question.Seat == seat && (seat >= 0 || a.Question.Faction == faction));
        _open.Add(new Asked(new Question(++_last, seat, faction, title, lines), pick));
        _published = null;
    }

    /// <summary>
    /// Does what was picked, when the answering seat was asked.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not ChooseLimbCommand answer) continue;

            int faction = Network.Clans.Of(world, answer);
            int at = _open.FindIndex(a => a.Question.Number == answer.Question && a.Question.AskedOf(answer.Seat, faction));
            if (at < 0) continue;

            var asked = _open[at];
            _open.RemoveAt(at);
            _published = null;
            if (answer.Row >= 0 && answer.Row < asked.Question.Lines.Count) asked.Pick(world, answer.Row);
        }
    }

    public object? Publish(World world) => _open.Count == 0 ? null : _published ??= new Questions([.. _open.Select(a => a.Question)]);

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
        if (_shownQuestion is not { } question) return;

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
        if (e.Action != "choose" || _shownQuestion is not { } question) return;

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
