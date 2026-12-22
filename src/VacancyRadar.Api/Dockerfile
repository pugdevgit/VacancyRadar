# Built from the repository root: docker compose build api
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS build
WORKDIR /source

# Project files first: packages are downloaded again only when these files change, not after every code change.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/VacancyRadar.Core/*.csproj src/VacancyRadar.Core/
COPY src/VacancyRadar.Infrastructure/*.csproj src/VacancyRadar.Infrastructure/
COPY src/VacancyRadar.Api/*.csproj src/VacancyRadar.Api/
RUN dotnet restore src/VacancyRadar.Api

COPY src/ src/
RUN dotnet publish src/VacancyRadar.Api --configuration Release --no-restore --output /app

# "chiseled": no shell and no package manager, runs as a non-root user.
# "extra": with ICU, so texts in Ukrainian are compared the same way as in the tests.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "VacancyRadar.Api.dll"]
