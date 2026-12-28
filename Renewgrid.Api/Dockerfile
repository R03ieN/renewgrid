# Stage 1: Restore & publish with the full .NET SDK
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Renewgrid.Api/Renewgrid.Api.csproj Renewgrid.Api/
RUN dotnet restore Renewgrid.Api/Renewgrid.Api.csproj

COPY Renewgrid.Api/ Renewgrid.Api/
RUN dotnet publish Renewgrid.Api/Renewgrid.Api.csproj -c Release -o /app/publish --no-restore

# Stage 2: Minimal ASP.NET Core runtime image
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# Create writable data folder for SQLite + WAL files before dropping to non-root user
RUN mkdir -p /app/data && chown -R app:app /app/data
USER app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/renewgrid.db"
EXPOSE 8080

ENTRYPOINT ["dotnet", "Renewgrid.Api.dll"]
