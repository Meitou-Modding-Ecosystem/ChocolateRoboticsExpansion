using System.Globalization;
using System.Xml.Linq;

namespace ChocolateRoboticsExpansion.Tests;

public sealed class CharacterWindowTests
{
    const string Game = """
        <MyGUI type="Layout">
          <Widget type="Window" position_real="0 0 0.26 0.572266" name="Root">
            <Widget type="Widget" position_real="0 0 0.988462 1">
              <Widget type="Widget" position_real="0.5 0.4 0.3 0.2" name="main"/>
            </Widget>
          </Widget>
        </MyGUI>
        """;

    static float[] At(XDocument layout, string name) => ((string)layout.Descendants("Widget").Single(w => (string?)w.Attribute("name") == name)
        .Attribute("position_real")!).Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();

    [Fact]
    public void The_band_is_added_below_and_the_game_s_widgets_stay_where_they_were()
    {
        var made = XDocument.Parse(CharacterWindow.WithBand(Game));
        float window = At(made, "Root")[3];
        Assert.True(window > 0.572266f);

        // in screen fractions: the window's inside is 45 pixels of 1080 short of it
        float Screen(float y, float height) => y * (height - 45f / 1080);
        Assert.Equal(Screen(0.4f, 0.572266f), Screen(At(made, "main")[1], window), 0.001f);
        foreach (var place in CharacterWindow.Places) Assert.InRange(At(made, place.Section)[1], At(made, "main")[1] + At(made, "main")[3], 1);
    }

    [Fact]
    public void No_two_boxes_of_the_band_touch()
    {
        var places = CharacterWindow.Places;
        for (int i = 0; i < places.Length; i++)
        {
            for (int k = i + 1; k < places.Length; k++)
            {
                var (a, b) = (places[i], places[k]);
                Assert.True(a.X + a.W < b.X || b.X + b.W < a.X || a.Y + a.H < b.Y || b.Y + b.H < a.Y, $"{a.Section} and {b.Section}");
            }
        }
    }
}
