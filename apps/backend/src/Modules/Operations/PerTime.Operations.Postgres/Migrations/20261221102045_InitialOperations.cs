using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "pertime");

            migrationBuilder.CreateTable(
                name: "accounts",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Mobile = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accounts", x => x.Id);
                    table.CheckConstraint("ck_account_mobile", "\"Mobile\" ~ '^09[0-9]{9}$'");
                });

            migrationBuilder.CreateTable(
                name: "categories",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.Id);
                    table.CheckConstraint("ck_category_parent", "\"ParentId\" IS NULL OR \"ParentId\" <> \"Id\"");
                    table.ForeignKey(
                        name: "FK_categories_categories_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "pertime",
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "account_roles",
                schema: "pertime",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_roles", x => new { x.AccountId, x.Role });
                    table.CheckConstraint("ck_account_role", "\"Role\" IN ('customer','provider','admin')");
                    table.ForeignKey(
                        name: "FK_account_roles_accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "businesses",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Province = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    City = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_businesses", x => x.Id);
                    table.CheckConstraint("ck_business_coordinates", "(\"Latitude\" IS NULL AND \"Longitude\" IS NULL) OR (\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180 AND \"Latitude\" IS NOT NULL AND \"Longitude\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_businesses_accounts_OwnerAccountId",
                        column: x => x.OwnerAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_businesses_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "pertime",
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "field_definitions",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Required = table.Column<bool>(type: "boolean", nullable: false),
                    OptionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_field_definitions", x => x.Id);
                    table.CheckConstraint("ck_field_options", "jsonb_typeof(\"OptionsJson\") = 'array'");
                    table.CheckConstraint("ck_field_type", "\"Type\" IN ('text','number','select')");
                    table.CheckConstraint("ck_field_version", "\"Version\" >= 1");
                    table.ForeignKey(
                        name: "FK_field_definitions_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "pertime",
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "business_services",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    IntervalDays = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_business_services", x => x.Id);
                    table.UniqueConstraint("AK_business_services_BusinessId_Id", x => new { x.BusinessId, x.Id });
                    table.CheckConstraint("ck_service_interval", "\"IntervalDays\" BETWEEN 1 AND 3650");
                    table.ForeignKey(
                        name: "FK_business_services_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_business_services_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "pertime",
                        principalTable: "categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "customer_relationships",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    Mobile = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ConsentState = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ConsentedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_relationships", x => x.Id);
                    table.UniqueConstraint("AK_customer_relationships_BusinessId_Id", x => new { x.BusinessId, x.Id });
                    table.CheckConstraint("ck_relationship_consent", "\"ConsentState\" IN ('pending','granted','revoked') AND (\"ConsentState\" <> 'granted' OR (\"CustomerAccountId\" IS NOT NULL AND \"ConsentedUtc\" IS NOT NULL))");
                    table.CheckConstraint("ck_relationship_mobile", "\"Mobile\" ~ '^09[0-9]{9}$'");
                    table.ForeignKey(
                        name: "FK_customer_relationships_accounts_CustomerAccountId",
                        column: x => x.CustomerAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_relationships_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "holidays",
                schema: "pertime",
                columns: table => new
                {
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_holidays", x => new { x.BusinessId, x.Date });
                    table.ForeignKey(
                        name: "FK_holidays_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_notifications_accounts_RecipientAccountId",
                        column: x => x.RecipientAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_notifications_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_intervals",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weekday = table.Column<int>(type: "integer", nullable: false),
                    Ordinal = table.Column<int>(type: "integer", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    End = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_intervals", x => x.Id);
                    table.CheckConstraint("ck_work_interval", "\"Weekday\" BETWEEN 0 AND 6 AND \"Ordinal\" BETWEEN 1 AND 2 AND \"Start\" < \"End\"");
                    table.ForeignKey(
                        name: "FK_work_intervals_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bookings",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    End = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookings", x => x.Id);
                    table.CheckConstraint("ck_booking_status", "\"Status\" IN ('pending','accepted','rejected','cancelled')");
                    table.CheckConstraint("ck_booking_time", "\"Start\" < \"End\"");
                    table.ForeignKey(
                        name: "FK_bookings_business_services_BusinessId_BusinessServiceId",
                        columns: x => new { x.BusinessId, x.BusinessServiceId },
                        principalSchema: "pertime",
                        principalTable: "business_services",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_bookings_customer_relationships_BusinessId_CustomerRelation~",
                        columns: x => new { x.BusinessId, x.CustomerRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reminder_preferences",
                schema: "pertime",
                columns: table => new
                {
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weekdays = table.Column<int>(type: "integer", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    LeadDays = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reminder_preferences", x => x.CustomerRelationshipId);
                    table.CheckConstraint("ck_reminder_preferences", "\"Weekdays\" BETWEEN 0 AND 127 AND \"LeadDays\" BETWEEN 1 AND 30");
                    table.ForeignKey(
                        name: "FK_reminder_preferences_customer_relationships_CustomerRelatio~",
                        column: x => x.CustomerRelationshipId,
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visits",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    VisitedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    BaseDue = table.Column<DateOnly>(type: "date", nullable: false),
                    ProviderDue = table.Column<DateOnly>(type: "date", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visits", x => x.Id);
                    table.CheckConstraint("ck_visit_dates", "\"BaseDue\" > \"VisitedOn\" AND \"ProviderDue\" > \"VisitedOn\"");
                    table.ForeignKey(
                        name: "FK_visits_business_services_BusinessId_BusinessServiceId",
                        columns: x => new { x.BusinessId, x.BusinessServiceId },
                        principalSchema: "pertime",
                        principalTable: "business_services",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visits_customer_relationships_BusinessId_CustomerRelationsh~",
                        columns: x => new { x.BusinessId, x.CustomerRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_events",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    End = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_booking_events_accounts_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_booking_events_bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "pertime",
                        principalTable: "bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visit_due_overrides",
                schema: "pertime",
                columns: table => new
                {
                    VisitId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    OverrideDate = table.Column<DateOnly>(type: "date", nullable: true),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visit_due_overrides", x => new { x.VisitId, x.AccountId });
                    table.ForeignKey(
                        name: "FK_visit_due_overrides_accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visit_due_overrides_visits_VisitId",
                        column: x => x.VisitId,
                        principalSchema: "pertime",
                        principalTable: "visits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visit_field_values",
                schema: "pertime",
                columns: table => new
                {
                    VisitId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefinitionVersion = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Required = table.Column<bool>(type: "boolean", nullable: false),
                    OptionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visit_field_values", x => new { x.VisitId, x.DefinitionId });
                    table.CheckConstraint("ck_snapshot_version", "\"DefinitionVersion\" >= 1 AND jsonb_typeof(\"OptionsJson\") = 'array'");
                    table.ForeignKey(
                        name: "FK_visit_field_values_field_definitions_DefinitionId",
                        column: x => x.DefinitionId,
                        principalSchema: "pertime",
                        principalTable: "field_definitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visit_field_values_visits_VisitId",
                        column: x => x.VisitId,
                        principalSchema: "pertime",
                        principalTable: "visits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_accounts_Mobile",
                schema: "pertime",
                table: "accounts",
                column: "Mobile",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_booking_events_ActorAccountId",
                schema: "pertime",
                table: "booking_events",
                column: "ActorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_booking_events_BookingId_CreatedUtc",
                schema: "pertime",
                table: "booking_events",
                columns: new[] { "BookingId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_BusinessId_BusinessServiceId",
                schema: "pertime",
                table: "bookings",
                columns: new[] { "BusinessId", "BusinessServiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_BusinessId_CustomerRelationshipId",
                schema: "pertime",
                table: "bookings",
                columns: new[] { "BusinessId", "CustomerRelationshipId" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_BusinessId_Date_Status_Start_End",
                schema: "pertime",
                table: "bookings",
                columns: new[] { "BusinessId", "Date", "Status", "Start", "End" });

            migrationBuilder.CreateIndex(
                name: "IX_business_services_CategoryId",
                schema: "pertime",
                table: "business_services",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_businesses_CategoryId",
                schema: "pertime",
                table: "businesses",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_businesses_OwnerAccountId",
                schema: "pertime",
                table: "businesses",
                column: "OwnerAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_categories_Name",
                schema: "pertime",
                table: "categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_categories_ParentId",
                schema: "pertime",
                table: "categories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_customer_relationships_BusinessId_CustomerAccountId",
                schema: "pertime",
                table: "customer_relationships",
                columns: new[] { "BusinessId", "CustomerAccountId" },
                unique: true,
                filter: "\"CustomerAccountId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_customer_relationships_BusinessId_Mobile",
                schema: "pertime",
                table: "customer_relationships",
                columns: new[] { "BusinessId", "Mobile" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_relationships_CustomerAccountId",
                schema: "pertime",
                table: "customer_relationships",
                column: "CustomerAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_field_definitions_CategoryId_Label",
                schema: "pertime",
                table: "field_definitions",
                columns: new[] { "CategoryId", "Label" },
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_field_definitions_CategoryId_Label_Version",
                schema: "pertime",
                table: "field_definitions",
                columns: new[] { "CategoryId", "Label", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_BusinessId",
                schema: "pertime",
                table: "notifications",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_RecipientAccountId_CreatedUtc",
                schema: "pertime",
                table: "notifications",
                columns: new[] { "RecipientAccountId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_notifications_RecipientAccountId_SourceKey",
                schema: "pertime",
                table: "notifications",
                columns: new[] { "RecipientAccountId", "SourceKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_visit_due_overrides_AccountId",
                schema: "pertime",
                table: "visit_due_overrides",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_visit_field_values_DefinitionId",
                schema: "pertime",
                table: "visit_field_values",
                column: "DefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_visits_BusinessId_BusinessServiceId",
                schema: "pertime",
                table: "visits",
                columns: new[] { "BusinessId", "BusinessServiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_visits_BusinessId_CustomerRelationshipId_VisitedOn",
                schema: "pertime",
                table: "visits",
                columns: new[] { "BusinessId", "CustomerRelationshipId", "VisitedOn" });

            migrationBuilder.CreateIndex(
                name: "IX_visits_BusinessId_ProviderDue",
                schema: "pertime",
                table: "visits",
                columns: new[] { "BusinessId", "ProviderDue" });

            migrationBuilder.CreateIndex(
                name: "IX_work_intervals_BusinessId_Weekday_Ordinal",
                schema: "pertime",
                table: "work_intervals",
                columns: new[] { "BusinessId", "Weekday", "Ordinal" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_roles",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "booking_events",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "holidays",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "notifications",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "reminder_preferences",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "visit_due_overrides",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "visit_field_values",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "work_intervals",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "bookings",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "field_definitions",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "visits",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "business_services",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "customer_relationships",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "businesses",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "accounts",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "categories",
                schema: "pertime");
        }
    }
}
