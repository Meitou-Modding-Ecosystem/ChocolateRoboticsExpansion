using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's side of surgery (docs/surgery.md): the right-click rows on a table with a patient on it or on the patient, and the recovery line in
/// the character panel.
/// </summary>
public sealed class SurgeryControls : IUiExtension
{
    public string Id => RoboticsMod.Id + ".surgery";

    /// <summary>
    /// The viewer's faction's patients of the last frame: a menu has no snapshot of its own.
    /// </summary>
    IReadOnlyList<PatientView> _patients = [];

    /// <summary>
    /// Adds the rows and the line.
    /// </summary>
    public static void Add(ModContext c)
    {
        c.AddGoalType(SurgerySystem.Row, ModText.Get(SurgerySystem.Bar));
        var controls = new SurgeryControls();
        c.AddUi(controls);
        c.AddFrame(frame => controls._patients = frame.Snapshot.Extra<SurgeryViews>()?.Of(frame.Snapshot.Viewer.Faction) ?? []);
    }

    public void Register(UiRegistration registration)
    {
        registration.AddMenuVerbs(menu => menu.Target is { Kind: UiMenuTargetKind.Building or UiMenuTargetKind.Furniture, Id: { } site }
            ? Rows(_patients.FirstOrDefault(p => p.Site == site), menu.Selected, menu.Tick, menu.Enqueue) : []);
        registration.AddCharacterMenuVerbs(menu =>
            Rows(_patients.FirstOrDefault(p => p.Patient == menu.Target.Id), menu.Selected, menu.Tick, menu.Enqueue));
        registration.AddCharacterPanelLines(panel => panel.Snapshot.Extra<SurgeryViews>()?.Recovering.TryGetValue(panel.Id, out double hours) == true
            ? [new UiCharacterLine(ModText.Get("Recovering"), Left(hours), Tooltip: ModText.Get("Weak after surgery: strength, dexterity, athletics, melee and dodge are 30% lower."
                + " It passes twice as fast in a bed."))]
            : []);
    }

    /// <summary>
    /// The operations the best of the selected can do on a patient: each prosthetic at hand for a limb still there, then each limb taken off, with
    /// the chance that it goes wrong (a prosthetic's name leaves no room for it in the row).
    /// </summary>
    public static IEnumerable<UiMenuVerb> Rows(PatientView? patient, IReadOnlyList<CharacterId> selected, long tick, Action<OperateCommand> order)
    {
        if (patient is null) yield break;

        var able = selected.Where(patient.Surgeons.ContainsKey).ToList();
        if (able.Count == 0) yield break;

        var surgeon = able.MaxBy(who => patient.Surgeons[who]);
        string risk = ModText.Format("{1}% risk", MathF.Round(SurgeryNumbers.BotchChance(patient.Surgeons[surgeon]) * 100));
        foreach (var part in patient.Parts.OrderBy(p => p.Slot))
        {
            var fit = new OperateCommand(surgeon, patient.Site, patient.Patient, part.Slot, part) { Tick = tick };
            yield return new UiMenuVerb(ModText.Format("Fit {1}", part.Name), () => order(fit));
        }

        foreach (int limb in patient.Limbs)
        {
            var cut = new OperateCommand(surgeon, patient.Site, patient.Patient, limb, null) { Tick = tick };
            yield return new UiMenuVerb(ModText.Format("Amputate {1} ({2})", ModText.Get(SurgerySystem.NameOf(limb)), risk), () => order(cut));
        }
    }

    /// <summary>
    /// Hours as the panel shows them.
    /// </summary>
    static string Left(double hours) => hours < 1 ? ModText.Get("under 1 h") : ModText.Format("{1} h", (int)hours);
}
