using VacancyRadar.Matcher;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddMatcher(builder.Configuration);

var host = builder.Build();
host.Run();
