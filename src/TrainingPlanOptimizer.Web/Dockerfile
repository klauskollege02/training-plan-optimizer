# Build and publish the application.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG APP_VERSION=0.1.0
WORKDIR /src
COPY ["src/TrainingPlanOptimizer.Web/TrainingPlanOptimizer.Web.csproj", "src/TrainingPlanOptimizer.Web/"]
COPY ["src/TrainingPlanOptimizer.Domain/TrainingPlanOptimizer.Domain.csproj", "src/TrainingPlanOptimizer.Domain/"]
COPY ["src/TrainingPlanOptimizer.Persistence/TrainingPlanOptimizer.Persistence.csproj", "src/TrainingPlanOptimizer.Persistence/"]
RUN dotnet restore "src/TrainingPlanOptimizer.Web/TrainingPlanOptimizer.Web.csproj"
COPY . .
WORKDIR /src/src/TrainingPlanOptimizer.Web
RUN dotnet publish "TrainingPlanOptimizer.Web.csproj" -c Release -o /app/publish --no-restore -p:Version=${APP_VERSION}

# Run the published application on the ASP.NET Core runtime image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "TrainingPlanOptimizer.Web.dll"]
