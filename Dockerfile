# Build stage: runs natively on the build machine and cross-compiles for the
# target platform, e.g. `docker buildx build --platform linux/arm64 .` on an x64 laptop
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Copy the code, then restore and publish. Restore needs the full source: since .NET 10
# the Blazor script (_framework/blazor.web.js) comes from a package the SDK only adds
# when it sees the .razor files, so restoring from the csproj alone drops it
COPY . .
RUN dotnet restore ClassFlow.csproj -a $TARGETARCH
RUN dotnet publish ClassFlow.csproj -c Release -a $TARGETARCH --no-restore -o /app/publish

# Runtime stage (.NET 10 images are Ubuntu 24.04)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Install curl for health check
RUN apt-get update && apt-get upgrade -y && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

# Create directories for data persistence
RUN mkdir -p /app/Database /app/Logs /app/wwwroot/uploads

# Copy the published app
COPY --from=build /app/publish .

# Set environment variables
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production
ENV DOTNET_RUNNING_IN_CONTAINER=true

# Expose port 5000 (avoiding conflicts with your existing services)
EXPOSE 5000

# Create non-root user for security
# Keep uid 1001: the persistent data folders on the server are owned by it
RUN groupadd --gid 1001 classflow && \
    useradd --uid 1001 --gid 1001 --create-home --shell /bin/bash classflow && \
    chown -R classflow:classflow /app
USER classflow

# Health check
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD curl -f http://localhost:5000/health || exit 1

# Start the application
ENTRYPOINT ["dotnet", "ClassFlow.dll"]