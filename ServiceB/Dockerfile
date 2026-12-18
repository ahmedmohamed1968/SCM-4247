FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["ServiceB/ServiceB.csproj", "ServiceB/"]
COPY ["ServiceB/Protos/", "ServiceB/Protos/"]

RUN dotnet restore "ServiceB/ServiceB.csproj"

COPY . .
WORKDIR /src/ServiceB

RUN dotnet publish "ServiceB.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ServiceB.dll"]
