FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# project files first: packages are only restored again when these change
COPY ["NewsAggregator.Domain/NewsAggregator.Domain.csproj", "NewsAggregator.Domain/"]
COPY ["NewsAggregator.Application/NewsAggregator.Application.csproj", "NewsAggregator.Application/"]
COPY ["NewsAggregator.Infrastructure/NewsAggregator.Infrastructure.csproj", "NewsAggregator.Infrastructure/"]
COPY ["NewsAggregator.Worker/NewsAggregator.Worker.csproj", "NewsAggregator.Worker/"]
RUN dotnet restore "NewsAggregator.Worker/NewsAggregator.Worker.csproj"
COPY . .
RUN dotnet publish "NewsAggregator.Worker/NewsAggregator.Worker.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "NewsAggregator.Worker.dll"]