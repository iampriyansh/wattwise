# ASP.NET Core backend

The supported backend is the .NET 10 Clean Architecture solution: `WattWise.API` owns HTTP/authentication, `WattWise.Application` owns contracts and validation, `WattWise.Domain` owns campus entities, `WattWise.Infrastructure` owns PostgreSQL/Identity/ML HTTP integration, and `WattWise.Tests` contains unit tests. The earlier Python API files in this folder are retained temporarily for migration reference; they are no longer part of the Docker or Render backend. Python runtime code is maintained under `ml-service/`.
