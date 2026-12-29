# Isolated admission model
Test-only; W03 owns production authority and replay protection.
Local C11 command: cc -std=c11 -pthread -Wall -Wextra -Werror model.c -o model && ./model
Observed PASS: single use, prior revocation, read/CAS revocation, 1000 concurrent pairs (C11 model only).
Managed command: dotnet run --project AdmissionPrototype.csproj -c Release
Managed execution pending. Neither model verifies native effects or durable restart/replay. Existing safety gates remain mandatory.
