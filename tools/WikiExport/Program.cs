using Meitou.Data.Fcs;
using WikiExport;

// dotnet run --project tools/WikiExport -- <Kenshi>/data <out>/ChocolateRoboticsExpansion.mod (docs/catalogue.md "The wiki")
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: WikiExport <Kenshi data folder> <output .mod>");
    return 2;
}

var file = WikiData.Build(WikiData.LoadBase(args[0]));
FcsWriter.WriteFile(file, args[1]);
Console.WriteLine($"{file.Records.Count} records written to {args[1]}");
return 0;
