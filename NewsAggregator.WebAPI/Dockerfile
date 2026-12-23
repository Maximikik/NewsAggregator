FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
# the app runs as a non-root user, so it needs its own writable log folder
RUN mkdir Logs && chown $APP_UID Logs
USER $APP_UID
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# project files first: packages are only restored again when these change
COPY ["NewsAggregator.Domain/NewsAggregator.Domain.csproj", "NewsAggregator.Domain/"]
COPY ["NewsAggregator.Application/NewsAggregator.Application.csproj", "NewsAggregator.Application/"]
COPY ["NewsAggregator.Infrastructure/NewsAggregator.Infrastructure.csproj", "NewsAggregator.Infrastructure/"]
COPY ["NewsAggregator.WebAPI/NewsAggregator.WebAPI.csproj", "NewsAggregator.WebAPI/"]
RUN dotnet restore "NewsAggregator.WebAPI/NewsAggregator.WebAPI.csproj"
COPY . .
RUN dotnet publish "NewsAggregator.WebAPI/NewsAggregator.WebAPI.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "NewsAggregator.WebAPI.dll"]