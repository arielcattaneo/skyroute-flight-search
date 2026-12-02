// Runs the whole system for local development with one command, plus the
// Aspire dashboard showing the API's logs, metrics and traces. Optional: the
// API and the frontend still run on their own, as the README describes.
var builder = DistributedApplication.CreateBuilder(args);

// The API with its own "http" launch profile, so it listens on port 5080 as it
// does on its own, and the frontend's dev proxy needs no change.
var api = builder.AddDotnetProject(
    "api",
    "../SkyRoute.Api/SkyRoute.Api.csproj",
    options => options.LaunchProfileName = "http");

// The Angular dev server (`npm start`) on its usual port, started once the API
// is up. Packages are not installed from here: `npm ci`, run once as for the
// dev server alone, installs exactly what the lockfile pins, where the
// `npm install` Aspire would run can rewrite the lockfile.
builder.AddJavaScriptApp("web", "../../frontend", "start")
    .WithNpm(install: false)
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WaitFor(api);

builder.Build().Run();
