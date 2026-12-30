# The build context is the root of the repository, because the API and the app share a project.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
WORKDIR /src
# First only the project files: the packages are then downloaded again only when these change.
COPY Directory.Build.props ./
COPY api/Ledenportaal.Shared/*.csproj api/Ledenportaal.Shared/
COPY api/Ledenportaal.Api/*.csproj api/Ledenportaal.Api/
RUN dotnet restore api/Ledenportaal.Api --arch $TARGETARCH
COPY api/Ledenportaal.Shared api/Ledenportaal.Shared
COPY api/Ledenportaal.Api api/Ledenportaal.Api
RUN dotnet publish api/Ledenportaal.Api --arch $TARGETARCH --no-restore --no-self-contained --output /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
RUN chmod -R a+rX /app \
    && mkdir /keys \
    && chown $APP_UID /keys
USER $APP_UID
EXPOSE 8080
# The image has no curl, but bash can ask for a page itself.
HEALTHCHECK --interval=5s --timeout=4s --start-period=90s --retries=5 CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /api/health HTTP/1.0\\r\\n\\r\\n' >&3 && head -1 <&3 | grep -q ' 200 '"]
ENTRYPOINT ["dotnet", "Ledenportaal.Api.dll"]
