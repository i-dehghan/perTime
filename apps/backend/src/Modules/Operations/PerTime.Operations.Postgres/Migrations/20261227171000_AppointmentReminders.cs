using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations;

// These tables are feature-owned, accessed as typed SQL projections. They do
// not change the existing EF entity snapshot or require a data backfill.
[DbContext(typeof(OperationsDbContext))]
[Migration("20261227171000_AppointmentReminders")]
public sealed class AppointmentReminders : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql("""
        CREATE TABLE pertime.appointment_reminders (
          "BookingId" uuid PRIMARY KEY REFERENCES pertime.bookings("Id") ON DELETE RESTRICT,
          "Enabled" boolean NOT NULL,
          "Amount" integer NOT NULL,
          "Unit" varchar(5) NOT NULL,
          "SmsEnabled" boolean NOT NULL,
          "PushEnabled" boolean NOT NULL,
          CONSTRAINT ck_appointment_reminder_lead CHECK (("Unit"='days' AND "Amount" BETWEEN 1 AND 30) OR ("Unit"='hours' AND "Amount" BETWEEN 1 AND 720)),
          CONSTRAINT ck_appointment_reminder_channels CHECK ("Enabled" OR (NOT "SmsEnabled" AND NOT "PushEnabled"))
        );
        CREATE TABLE pertime.customer_push_subscriptions (
          "Id" uuid PRIMARY KEY,
          "AccountId" uuid NOT NULL REFERENCES pertime.accounts("Id") ON DELETE RESTRICT,
          "EndpointHash" varchar(64) NOT NULL UNIQUE,
          "Endpoint" varchar(2048) NOT NULL,
          "PublicKey" varchar(128) NOT NULL,
          "AuthSecret" varchar(32) NOT NULL,
          "Active" boolean NOT NULL,
          "UpdatedUtc" timestamptz NOT NULL
        );
        CREATE INDEX ix_push_subscriptions_account ON pertime.customer_push_subscriptions ("AccountId","Active");
        CREATE TABLE pertime.appointment_push_deliveries (
          "NotificationId" uuid NOT NULL REFERENCES pertime.notifications("Id") ON DELETE RESTRICT,
          "SubscriptionId" uuid NOT NULL REFERENCES pertime.customer_push_subscriptions("Id") ON DELETE RESTRICT,
          "State" varchar(16) NOT NULL CHECK ("State" IN ('sending','accepted','retry','failed','unknown')),
          "Attempts" integer NOT NULL CHECK ("Attempts" BETWEEN 1 AND 4),
          "NextAttemptUtc" timestamptz NOT NULL,
          PRIMARY KEY ("NotificationId","SubscriptionId")
        );
        """);
    protected override void Down(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql("""
        DROP TABLE pertime.appointment_push_deliveries;
        DROP TABLE pertime.customer_push_subscriptions;
        DROP TABLE pertime.appointment_reminders;
        """);
}
