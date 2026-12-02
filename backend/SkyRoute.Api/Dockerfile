# The API image. The build context is the repository root, because the build
# needs global.json and the shared Directory.Build.props:
#   docker build -f backend/SkyRoute.Api/Dockerfile .
# compose.yaml at the root builds it this way.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore from the project files alone first, so the packages layer is reused
# until a project file changes.
COPY global.json ./
COPY backend/Directory.Build.props backend/
COPY backend/SkyRoute.Domain/SkyRoute.Domain.csproj backend/SkyRoute.Domain/
COPY backend/SkyRoute.Application/SkyRoute.Application.csproj backend/SkyRoute.Application/
COPY backend/SkyRoute.Infrastructure/SkyRoute.Infrastructure.csproj backend/SkyRoute.Infrastructure/
COPY backend/SkyRoute.ServiceDefaults/SkyRoute.ServiceDefaults.csproj backend/SkyRoute.ServiceDefaults/
COPY backend/SkyRoute.Api/SkyRoute.Api.csproj backend/SkyRoute.Api/
RUN dotnet restore backend/SkyRoute.Api/SkyRoute.Api.csproj

COPY backend/ backend/
RUN dotnet publish backend/SkyRoute.Api/SkyRoute.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./

# The image's own non-root user. ASP.NET Core listens on port 8080 in this
# image by default.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SkyRoute.Api.dll"]
