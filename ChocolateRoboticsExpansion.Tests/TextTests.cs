using GutenStructure.Localisation;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The texts the shared translation tests cannot find in the source (constants, the catalogue's records) are in every catalogue.
/// </summary>
public sealed class TextTests
{
    /// <summary>
    /// The names and descriptions of the catalogue's records a player reads.
    /// </summary>
    static IEnumerable<string> CatalogueTexts() => RoboticsMod.Catalogue()
        .SelectMany(p => p.Records)
        .Where(r => RoboticsData.Shown.Contains(Enum.Parse<FcsRecordType>(r.Type)))
        .SelectMany(r => (r.Strings ?? []).Where(s => s.Key is "description" or "Description" && s.Value.Length > 0).Select(s => s.Value).Prepend(r.Name));

    [Fact]
    public void Constant_texts_are_translated_into_every_Kenshi_language()
    {
        string[] constants = [ChipInstall.Carried, ChipWork.Bar, SurgerySystem.Bar, "+{1}% attack speed", "+{1}% dodge speed", "+{1}% attack (arm) or dodge (leg) speed"];

        foreach (string code in ModText.Languages)
            Assert.All(constants, text => Assert.NotEqual(text, ModText.Lookup(code, text)));
    }

    [Fact]
    public void Catalogue_names_and_descriptions_are_in_every_Kenshi_language()
    {
        var texts = CatalogueTexts().Distinct().ToList();
        Assert.NotEmpty(texts);

        foreach (string code in ModText.Languages)
            Assert.All(texts, text => Assert.True(ModText.Catalogue(code).ContainsKey(text), $"{code} lacks \"{text}\""));
    }
}
