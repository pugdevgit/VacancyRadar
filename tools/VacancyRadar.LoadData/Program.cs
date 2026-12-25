using System.Diagnostics;
using Npgsql;
using VacancyRadar.LoadData;

// The database of docker-compose.load.yml; its password is not a secret.
const string loadDatabase = "Host=localhost;Port=5433;Database=vacancyradar;Username=vacancyradar;Password=load";

var method = args.ElementAtOrDefault(1) ?? "copy";
if (!int.TryParse(args.ElementAtOrDefault(0), out var count) || count <= 0 || method is not ("copy" or "insert"))
{
    Console.Error.WriteLine("Usage: VacancyRadar.LoadData <how many vacancies> [copy|insert]");
    return 1;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

await using var database = NpgsqlDataSource.Create(loadDatabase);
var loader = new VacancyLoader(database);
// The load is one transaction, so nothing is left half done.
var state = "Nothing was loaded.";
try
{
    await loader.ThrowIfNotEmptyAsync(stop.Token);

    var time = Stopwatch.StartNew();
    var vacancies = VacancyGenerator.Create(count);
    await (method == "copy" ? loader.CopyAsync(vacancies, stop.Token) : loader.InsertAsync(vacancies, stop.Token));
    Console.WriteLine($"{method}: {count} vacancies in {time.Elapsed.TotalSeconds:F1} s, {count / time.Elapsed.TotalSeconds:F0} per second");

    state = "The vacancies are loaded, but VACUUM ANALYZE did not finish.";
    await loader.AnalyzeAsync(stop.Token);
    return 0;
}
catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or OperationCanceledException)
{
    Console.Error.WriteLine($"{state} {ex.Message}");
    return 1;
}
