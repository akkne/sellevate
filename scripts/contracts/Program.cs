using Sellevate.Api;
using Sellevate.Contracts;

var output = Path.GetFullPath(args.Single());
var modules = ApiModules.Select(null);
var storage = modules.Where(module => module.Storage is not null).ToArray();
if (modules.Count != 9 || storage.Length != 7)
{
    throw new InvalidOperationException("Проверьте состав API и схем PostgreSQL.");
}

await HttpContracts.WriteAsync(Path.Combine(output, "http"), modules);
DatabaseContracts.Write(Path.Combine(output, "database"), storage);
