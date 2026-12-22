using VacancyRadar.Notifier;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddNotifier(builder.Configuration);

var host = builder.Build();
host.Run();
