using HEAL.HeuristicLib.Configuration;
using PackageConsumer;

// Discovery finds the consumer record, and its setting survives export, JSON and construction.
var catalog = ConfigurationCatalog.Discover(typeof(Offset).Assembly);
var original = new Offset(0.25);
var json = ConfigurationJson.Write(catalog.Export(original));
var restored = catalog.Build<Offset>(ConfigurationJson.Read(json));

if (restored != original)
{
    throw new InvalidOperationException($"The JSON roundtrip returned {restored} instead of {original}.");
}

Console.WriteLine(json);
