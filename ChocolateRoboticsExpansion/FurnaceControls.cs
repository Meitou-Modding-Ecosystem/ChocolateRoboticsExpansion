using GutenStructure.Localisation;
using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's side of the power core furnace (docs/power-core-furnace.md): the right-click rows that move the core, the core's bar in the
/// building's panel, and the core drawn on the furnace.
/// </summary>
public sealed class FurnaceControls : IUiExtension
{
    /// <summary>
    /// Where a core stands on the furnace, in the model's units: on the rim of the socket the pipes lead to.
    /// </summary>
    static readonly Vector3 Socket = new(8.5f, 7.6f, 0.9f);

    public string Id => RoboticsMod.Id + ".furnace";

    /// <summary>
    /// The furnaces of the last frame: a menu has no snapshot of its own.
    /// </summary>
    IReadOnlyList<FurnaceView> _furnaces = [];

    /// <summary>
    /// The faction of the player whose game it is, as of the last frame.
    /// </summary>
    int _viewer = -1;

    /// <summary>
    /// Whether furnace <paramref name="site"/> is <paramref name="viewer"/>'s: only its own clan moves its core.
    /// </summary>
    public static bool Own(IReadOnlyList<FurnaceView> furnaces, string site, int viewer) => furnaces.Any(f => f.Site == site && f.Owner == viewer);

    /// <summary>
    /// Adds the rows, the bar and the drawn cores.
    /// </summary>
    public static void Add(ModContext c)
    {
        var controls = new FurnaceControls();
        c.AddUi(controls);
        c.AddFrame(frame =>
        {
            controls._furnaces = frame.Snapshot.Extra<FurnaceViews>()?.All ?? [];
            controls._viewer = frame.Snapshot.Viewer.Faction;
            foreach (var furnace in controls._furnaces)
            {
                if (furnace.Charge is null) continue;

                var place = Matrix4x4.CreateTranslation(Socket) * Matrix4x4.CreateFromQuaternion(furnace.Rotation)
                    * Matrix4x4.CreateTranslation(furnace.Position);
                c.Meshes.DrawBuilding("core/" + furnace.Site, PowerCoreFurnace.ShownCore, place);
            }
        });
    }

    public void Register(UiRegistration registration)
    {
        registration.AddMenuVerbs(menu => menu.Target is { Kind: UiMenuTargetKind.Building, Id: { } site } && menu.Target.Record == PowerCoreFurnace.Id
            && Own(_furnaces, site, _viewer)
                ? [Row(menu, site)]
                : []);
        registration.AddBuildingRows(panel => panel.Building is { Owned: true, SiteId: { } site } && panel.Building.Record == PowerCoreFurnace.Id
            && panel.Snapshot.Extra<FurnaceViews>()?.All.FirstOrDefault(f => f.Site == site) is { } furnace ? [Bar(furnace)] : []);
    }

    /// <summary>
    /// The row that takes the core out, or puts one in when the furnace is empty.
    /// </summary>
    UiMenuVerb Row(UiMenuTargetContext menu, string site)
    {
        bool holds = _furnaces.FirstOrDefault(f => f.Site == site)?.Charge is not null;
        return new UiMenuVerb(holds ? ModText.Get("Take Out Power Core") : ModText.Get("Put In Power Core"),
            () => menu.Enqueue(new MoveCoreCommand(menu.Selected, site, !holds) { Tick = menu.Tick }));
    }

    /// <summary>
    /// The bar of the core's charge.
    /// </summary>
    public static UiBuildingRow Bar(FurnaceView furnace) => furnace.Charge is not { } charge
        ? new UiBuildingRow(ModText.Get("Power Core"), 0, ModText.Get("none"), ModText.Get("Right-click the furnace to put a power core in."))
        : new UiBuildingRow(ModText.Get("Power Core"), charge, ((int)(charge * 100)).ToString(CultureInfo.InvariantCulture),
            charge >= 1 ? ModText.Get("Fully charged.") : furnace.Burning ? ModText.Get("Charging.") : ModText.Get("Out of fuel."));
}
