#!/bin/bash
set -e

dotnet tool restore
dotnet format . --exclude ./src/Personal.Budget.Api/Persistence/Migrations -v d
dotnet csharpier format .
