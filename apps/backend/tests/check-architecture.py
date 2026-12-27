"""Fail if the production presentation layer reintroduces EF or concrete use-case adapters."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[3]
backend=root/'apps/backend/src'
core=backend/'Modules/Operations/PerTime.Operations'
api=backend/'Hosts/PerTime.Api'
ports={p.stem.removesuffix('Port') for p in core.rglob('*Port.cs')}
assert len(ports)>=29, 'Missing bounded application ports'
for module in (core,backend/'Modules/Identity/PerTime.Identity'):
    for layer in ('Domain','Application'):
        for p in module.rglob(f'{layer}/*.cs'):
            source=p.read_text()
            assert not re.search(r'using\s+(?:Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|Npgsql|PerTime\.\w+\.Postgres)\b',source), p
for p in api.glob('*.cs'):
    # Host composition/migrations, readiness, temporary SQLite acceptance and its adapter
    # are not application endpoint orchestration. The push worker uses only an independent
    # protocol codec (not a database/transaction dependency) from the infrastructure assembly.
    if p.name in {'Program.cs','AccountAuthentication.cs'} or p.name.startswith(('Local','Workspace')):
        continue
    source=p.read_text()
    assert not re.search(r'\b(?:OperationsDbContext|IdentityDbContext|TenantScope|Microsoft\.EntityFrameworkCore)\b',source),p
    assert 'using PerTime.Operations.Postgres;' not in source,p
    for port in ports:
        assert not re.search(rf'(?:Get(?:Required)?Service\s*<\s*{port}\s*>|\bnew\s+{port}\s*\()',source),(p,port)
print(f'Architecture source guard passed: {len(ports)} application contracts; production endpoint/worker imports and dependencies checked.')

local_transport=(api/'WorkspaceBookings.cs').read_text()
assert 'ILocalBookingOperations' in local_transport and 'LocalBookingCommands' in local_transport
assert not re.search(r'\b(?:WorkspaceDb|BookingRealtimeBus|ExecuteSql|SqlQuery|Microsoft\.EntityFrameworkCore)\b',local_transport), 'SQLite booking transport leaked infrastructure'
local_store=(api/'WorkspaceBookingStore.cs').read_text()
assert not re.search(r'\b(?:IResult|Results|ClaimsPrincipal|HttpContext|BookingRealtimeBus)\b',local_store), 'SQLite booking store leaked transport'
assert 'BookingLifecycle.Evaluate' in local_store
assert 'BookingLifecycle.Evaluate' in (backend/'Modules/Operations/PerTime.Operations.Postgres/Bookings/Infrastructure/BookingEngine.cs').read_text()
print('Local and PostgreSQL booking adapters share domain state transitions; local transport boundary verified.')
