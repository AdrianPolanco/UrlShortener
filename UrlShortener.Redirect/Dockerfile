# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.
#
# Build context is the repo root (see <DockerfileContext> in UrlShortener.Redirect.csproj):
# this service references the sibling UrlShortener.ServiceDefaults project, which must
# be inside the build context for `dotnet restore` to resolve it.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["NuGet.config", "."]
COPY ["UrlShortener.Redirect/UrlShortener.Redirect.csproj", "UrlShortener.Redirect/"]
COPY ["UrlShortener.ServiceDefaults/UrlShortener.ServiceDefaults.csproj", "UrlShortener.ServiceDefaults/"]
RUN dotnet restore "UrlShortener.Redirect/UrlShortener.Redirect.csproj"
COPY ["UrlShortener.Redirect/", "UrlShortener.Redirect/"]
COPY ["UrlShortener.ServiceDefaults/", "UrlShortener.ServiceDefaults/"]
WORKDIR "/src/UrlShortener.Redirect"
RUN dotnet build "./UrlShortener.Redirect.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./UrlShortener.Redirect.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "UrlShortener.Redirect.dll"]
