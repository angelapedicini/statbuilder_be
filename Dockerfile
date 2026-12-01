# ---- Build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# prima solo il csproj: il restore resta in cache se cambiano solo i sorgenti
COPY StatBuilder_be/StatBuilder_be.csproj StatBuilder_be/
RUN dotnet restore StatBuilder_be/StatBuilder_be.csproj

COPY . .
RUN dotnet publish StatBuilder_be/StatBuilder_be.csproj -c Release -o /app/publish --no-restore

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .

# Render instrada il traffico sulla porta 10000 (valore predefinito di PORT)
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "StatBuilder_be.dll"]