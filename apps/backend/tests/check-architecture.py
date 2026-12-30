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

# A source-free integration manifest is the only project that can depend on all contexts.
# Neither an individual context nor the shared kernel may depend back on a manifest.
contexts = ('Accounts','Administration','Bookings','Businesses','Catalog','Commerce','Notifications','Relationships','Support','Visits')
operations = modules / 'Operations'
def context(name, layer): return operations / name / f'PerTime.Operations.{name}.{layer}'
kernel = operations / 'SharedKernel/PerTime.Operations.SharedKernel'
domains = {context(c, 'Domain') for c in contexts}
applications = {context(c, 'Application') for c in contexts}
assert not source_files(core) and not source_files(od), 'Compatibility manifests must remain source-free'
assert references(od) == {kernel.name} | {d.name for d in domains}
assert references(core) == {od.name} | {a.name for a in applications}
assert not references(kernel)
assert references(identity) == {idom.name} and not references(idom)
assert not any(packages(p) for p in (core, od, kernel, identity, idom, *domains, *applications))
for c in contexts:
    domain = context(c,'Domain'); application = context(c,'Application')
    domain_allowed = {kernel.name} if c in ('Bookings','Businesses','Catalog','Visits') else set()
    app_allowed = {domain.name}
    if c == 'Businesses': app_allowed |= {kernel.name,context('Visits','Application').name}
    if c == 'Notifications': app_allowed |= {kernel.name,context('Visits','Application').name,context('Bookings','Application').name,context('Commerce','Application').name}
    assert references(domain) == domain_allowed, (domain,references(domain),domain_allowed)
    assert references(application) == app_allowed, (application,references(application),app_allowed)
    assert source_files(domain) and source_files(application), 'No empty context projects allowed'
    for entity_file in domain.glob('Entities.cs'):
        assert not re.search(r'\{\s*get;\s*set;',entity_file.read_text()), 'Domain state must not have public setters'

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

ports = {p.stem.removesuffix('Port') for folder in applications for p in folder.rglob('*Port.cs')}
assert len(ports) >= 29
for folder in (*applications, *domains, kernel, identity, idom):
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
assert 'row.PlanChange' in (pg / 'Bookings/Infrastructure/BookingEngine.cs').read_text()
assert 'row.ApplyChange' in (pg / 'Bookings/Infrastructure/BookingEngine.cs').read_text()
assert 'BookingLifecycle.Evaluate' in (context('Bookings','Domain') / 'Entities.cs').read_text()
print('Local and PostgreSQL booking adapters share domain state transitions; local transport boundary verified.')

# Ensure representative HTTP entrypoints invoke a real Application case in each context,
# not simply a renamed adapter interface or a type held by the composition root.
for feature, name in (("Identity","VerifiedAccountAccess"),("Bookings","BookingCommands"),("Businesses","BusinessProfileCommands"),("Catalog","CatalogCommands"),("Commerce","SubscriptionUseCases"),("Notifications","AppointmentReminderUseCases"),("Relationships","ConsentUseCases"),("Support","SupportUseCases"),("Visits","VisitUseCases"),("Administration","AdministrationQueries")):
    assert any(name in p.read_text() for p in source_files(http/feature)), (feature,name)
print('Ten independent Operations context project graphs and endpoint-reachable Application use cases verified.')

for feature,name in (("Commerce","WalletUseCases"),("Commerce","SandboxCheckoutUseCases"),("Bookings","ScheduleUseCases")):
    assert any(name in p.read_text() for p in source_files(http/feature)), (feature,name)
assert "WalletLedger.Append" in (pg / "Commerce/Infrastructure/SmsWallet.cs").read_text()
assert "BusinessSubscription.Record" in (pg / "Commerce/Infrastructure/Subscriptions.cs").read_text()
assert "BusinessSubscription.Record" in (pg / "Commerce/Infrastructure/PaymentSettlement.cs").read_text()
assert "gateway.Decide" in (pg / "Commerce/Infrastructure/SandboxPayments.cs").read_text()
assert "WorkInterval.Create" in (pg / "Bookings/Infrastructure/BusinessSchedule.cs").read_text()
print("Stage 63: actual Commerce and Schedule use cases and domain writes verified.")

for feature,name in (("Relationships","RelationshipQrUseCases"),("Notifications","NotificationInboxUseCases")):
    assert any(name in p.read_text() for p in source_files(http/feature)), (feature,name)
assert "CapacityWatch.StartWatching" in (pg / "Bookings/Infrastructure/CapacityAlerts.cs").read_text()
assert "watch.Fulfill" in (pg / "Bookings/Infrastructure/CapacityAlerts.cs").read_text()
assert "CustomerCheckIn.Issue" in (pg / "Relationships/Infrastructure/CheckInTokens.cs").read_text()
assert "MembershipInvitation.Issue" in (pg / "Relationships/Infrastructure/MembershipInvitationTokens.cs").read_text()
assert "Notification.Raise" in (pg / "Bookings/Infrastructure/CapacityAlerts.cs").read_text()
print("Stage 64: capacity lifecycle, QR purpose and bounded inbox use cases verified.")
