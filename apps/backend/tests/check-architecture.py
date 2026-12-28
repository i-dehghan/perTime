"""Enforce compile-time DDD and adapter boundaries, not only folder naming."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[3]
backend = root / 'apps/backend/src'
modules = backend / 'Modules'
core = modules / 'Operations/PerTime.Operations'
identity = modules / 'Identity/PerTime.Identity'
od = modules / 'Operations/PerTime.Operations.Domain'
idom = modules / 'Identity/PerTime.Identity.Domain'
blocks = backend / 'BuildingBlocks'
http = blocks / 'PerTime.Presentation.Http'
local = blocks / 'PerTime.LocalWorkspace'
host = backend / 'Hosts/PerTime.Api'
delivery = blocks / 'PerTime.NotificationAdapters'
composition = blocks / 'PerTime.Hosting'
protocol = blocks / 'PerTime.Push.Protocol'
pg = modules / 'Operations/PerTime.Operations.Postgres'

def source_files(folder):
    return [p for p in folder.rglob('*.cs') if not {'bin', 'obj'} & set(p.relative_to(folder).parts)]

def references(project):
    tree = ET.parse(project / (project.name + '.csproj'))
    return {Path(x.attrib['Include']).stem for x in tree.iter('ProjectReference')}

def packages(project):
    tree = ET.parse(project / (project.name + '.csproj'))
    return {x.attrib['Include'] for x in tree.iter('PackageReference')}

assert references(od) == references(idom) == set()
assert packages(od) == packages(idom) == set()
assert references(core) == {od.name}
assert references(identity) == {idom.name}
assert not packages(core) and not packages(identity)
assert references(http) == {core.name, identity.name}
assert references(delivery) == {core.name, identity.name, protocol.name}
assert references(protocol) == {core.name}
assert references(pg) == {core.name, protocol.name}
identity_pg = modules / 'Identity/PerTime.Identity.Postgres'
assert references(identity_pg) == {identity.name}
assert references(composition) == {core.name, identity.name, pg.name, identity_pg.name, http.name, delivery.name}
assert references(local) == {composition.name, http.name}
assert references(host) == {composition.name, http.name, local.name}
assert local.name not in references(composition)
assert not any("Sqlite" in name or "Npgsql" in name or "EntityFramework" in name for name in packages(host))
tree = ET.parse(host / (host.name + '.csproj'))
local_reference = next(x for x in tree.iter('ProjectReference') if Path(x.attrib['Include']).stem == local.name)
assert local_reference.attrib.get('Condition') == "'$(IncludeLocalWorkspace)' == 'true'"

ports = {p.stem.removesuffix('Port') for p in core.rglob('*Port.cs')}
assert len(ports) >= 29
for folder in (core, identity, od, idom):
    for p in source_files(folder):
        assert not re.search(r'using\s+(?:Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|Npgsql|PerTime\.\w+\.Postgres)\b', p.read_text()), p

for folder in (http, delivery, protocol, host):
    for p in source_files(folder):
        source = p.read_text()
        assert not re.search(r'\b(?:OperationsDbContext|IdentityDbContext|TenantScope|Microsoft\.EntityFrameworkCore|Npgsql)\b', source), p
        assert 'using PerTime.Operations.Postgres;' not in source, p
        for port in ports:
            assert not re.search(rf'(?:Get(?:Required)?Service\s*<\s*{port}\s*>|\bnew\s+{port}\s*\()', source), (p, port)
assert {p.name for p in source_files(host)} == {'Program.cs'}, 'Executable Host must contain only the composition entry point'
assert not any('Workspace' in p.name for p in source_files(http))
assert not any('Worker' in p.name for p in source_files(http))
assert not any('Endpoints' in p.name for p in source_files(delivery))
print(f'Compile-time project graph and source guard passed: distinct Domain, Application, HTTP, delivery, local persistence and Host; {len(ports)} application contracts.')

local_transport = (local / 'Features/Bookings/WorkspaceBookings.cs').read_text()
assert 'ILocalBookingOperations' in local_transport and 'LocalBookingCommands' in local_transport
assert not re.search(r'\b(?:WorkspaceDb|BookingRealtimeBus|ExecuteSql|SqlQuery|Microsoft\.EntityFrameworkCore)\b', local_transport)
local_store = (local / 'Features/Bookings/WorkspaceBookingStore.cs').read_text()
assert not re.search(r'\b(?:IResult|Results|ClaimsPrincipal|HttpContext|BookingRealtimeBus)\b', local_store)
assert 'BookingLifecycle.Evaluate' in local_store
assert 'BookingLifecycle.Evaluate' in (pg / 'Bookings/Infrastructure/BookingEngine.cs').read_text()
print('Local and PostgreSQL booking adapters share domain state transitions; local transport boundary verified.')
