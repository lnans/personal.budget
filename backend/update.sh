#!/bin/bash
dotnet tool restore
dotnet tool update --all
dotnet outdated -u
