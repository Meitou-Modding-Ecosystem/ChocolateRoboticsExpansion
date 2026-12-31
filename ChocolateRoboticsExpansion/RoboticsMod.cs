using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;
using Meitou.Simulation;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Chocolate Robotics Expansion: cybernetic limbs and exoskeleton modules from the community's robotics mods in one package (docs/catalogue.md).
/// Its records are made in the data phase from the embedded catalogue, using another installed mod's copy of an item in place of its own
/// unless the player chose otherwise, so the shipped ChocolateRoboticsExpansion.mod is empty.
/// </summary>
public sealed class RoboticsMod : IMod, IModDataPhase
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "chocolate.robotics";

    /// <summary>
    /// The player's settings.
    /// </summary>
    public RoboticsSettings Settings { get; } = new();

    /// <summary>
    /// The catalogue: every package embedded as <c>Catalogue/*.json</c>, in name order.
    /// </summary>
    public static IReadOnlyList<CataloguePackage> Catalogue()
    {
        var assembly = typeof(RoboticsMod).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(n => n.Contains(".Catalogue.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(n)!);
                return CataloguePackage.Parse(reader.ReadToEnd());
            })];
    }

    public void EditData(ModDataContext c)
    {
        var saved = RoboticsSettings.ReadSaved(Id, [Directory.GetCurrentDirectory(), AppContext.BaseDirectory]);
        var (file, outcomes) = RoboticsData.Build(c.Data, Catalogue(), key => RoboticsSettings.UseOurs(saved, key));
        UpgradeData.AddTo(file, c.Data);
        foreach (var record in file.Records) c.Apply(record);
        HiddenBodies.Apply(c);
        foreach (var o in outcomes) c.Log($"{o.Key}: {o.Added} added, {o.Reused} taken from an installed mod, {o.Edits} vendor/bench/research edits");
    }

    public void Initialize(ModContext c)
    {
        ModText.Register(c);
        c.Harmony.PatchAll(typeof(RoboticsMod).Assembly);
        Commands.Register(c);
        Views.Register(c);
        WhatsNewWindow.Add(c, c.AddSettings(Settings));
        EquipmentSlots.Add(c);
        CharacterWindow.Add(c);
        var work = new ChipWork();
        var install = ChipInstall.Add(c, work);
        c.AddUi(new ArmourTips(Settings));
        LimbBench.AddRow(c);
        ArmourFrame.Add(c);
        var console = new LimbConsole();
        console.Add(c);
        FurnaceControls.Add(c);
        SurgeryControls.Add(c);
        var glow = new ShockGlow();
        var flames = new RocketFlames();
        var wave = new BerserkerWave();
        var flashes = new FlareShow();
        c.AddSystem("exoskeletons", _ => new ExoskeletonSystem(Settings), SystemAnchor.End);
        c.AddSystem("rocket-pack", _ => new RocketPackSystem(), SystemAnchor.End);
        c.AddSystem("rocket-raiders", context => new RocketRaiders(context.Data), SystemAnchor.End);
        c.AddSystem("crab-bosses", context => new CrabBosses(context.Data), SystemAnchor.End);
        c.AddSystem("crab-bracing", _ => new CuirassBracing(Settings), SystemAnchor.End);
        c.AddSystem("cuirass-abilities", _ => new CuirassAbilitySystem(Settings), SystemAnchor.End);
        c.AddSystem("set-flares", _ => new FlareSystem(), SystemAnchor.End);
        c.AddSystem("set-healing", _ => new SetHealingSystem(Settings), SystemAnchor.End);
        c.AddSystem("armour-bonuses", _ => new ArmourBonusSystem(), SystemAnchor.End);
        c.AddSystem("limb-chips", _ => new LimbChipSystem(Settings), SystemAnchor.End);
        c.AddSystem("limb-bench", context => new LimbBench(console, install.Choice, work, context.Data.Items), SystemAnchor.End);
        work.Add(c);
        c.AddSystem("surgical-table", _ => new SurgicalTable(), SystemAnchor.End);
        c.AddSystem("surgery", context => new SurgerySystem(context.Data), SystemAnchor.End);
        c.AddSystem("power-core-furnace", _ => new PowerCoreFurnace(), SystemAnchor.End);
        c.AddFrame(frame =>
        {
            glow.Show(frame.Snapshot.Extra<ShockArms>()?.All ?? []);
            flames.Show(frame.Snapshot.Extra<RocketBoosts>()?.All ?? []);
            flashes.Show(frame.Snapshot.Extra<SetFlares>()?.All ?? []);
            wave.Show(frame.Snapshot.Extra<BerserkerSwings>()?.All ?? []);
            if (frame.Paused) return;

            glow.Draw(c, frame.Seconds);
            flames.Draw(c);
            wave.Draw(c);
            flashes.Draw(c);
        });
    }
}
