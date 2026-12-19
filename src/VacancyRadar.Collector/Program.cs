using VacancyRadar.Collector;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddCollector(builder.Configuration);

var host = builder.Build();
host.Run();
