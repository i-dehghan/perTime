using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PerTime.Operations.Postgres;
public sealed class OperationsDbContext(DbContextOptions<OperationsDbContext> options):DbContext(options)
{
    public DbSet<Account> Accounts=>Set<Account>();
    public DbSet<AccountRole> AccountRoles=>Set<AccountRole>();
    public DbSet<InitialAdminAudit> InitialAdminAudits=>Set<InitialAdminAudit>();
    public DbSet<AccountSession> AccountSessions=>Set<AccountSession>();
    public DbSet<CustomerCheckIn> CustomerCheckIns=>Set<CustomerCheckIn>();
    public DbSet<MembershipInvitation> MembershipInvitations=>Set<MembershipInvitation>();
    public DbSet<SubscriptionPlan> SubscriptionPlans=>Set<SubscriptionPlan>();
    public DbSet<BusinessSubscription> BusinessSubscriptions=>Set<BusinessSubscription>();
    public DbSet<PaymentIntent> PaymentIntents=>Set<PaymentIntent>();
    public DbSet<SandboxGatewayTransaction> SandboxGatewayTransactions=>Set<SandboxGatewayTransaction>();
    public DbSet<VerifiedWalletPayment> VerifiedWalletPayments=>Set<VerifiedWalletPayment>();
    public DbSet<SmsWalletEntry> SmsWalletEntries=>Set<SmsWalletEntry>();
    public DbSet<SmsDelivery> SmsDeliveries=>Set<SmsDelivery>();
    public DbSet<SmsTariffRevision> SmsTariffRevisions=>Set<SmsTariffRevision>();
    public DbSet<SupportTicket> SupportTickets=>Set<SupportTicket>();
    public DbSet<SupportMessage> SupportMessages=>Set<SupportMessage>();
    public DbSet<PlatformSettings> PlatformSettings=>Set<PlatformSettings>();
    public DbSet<ServiceCategory> Categories=>Set<ServiceCategory>();
    public DbSet<Business> Businesses=>Set<Business>();
    public DbSet<BusinessPhoto> BusinessPhotos=>Set<BusinessPhoto>();
    public DbSet<CustomerSavedBusiness> CustomerSavedBusinesses=>Set<CustomerSavedBusiness>();
    public DbSet<CustomerRelationship> CustomerRelationships=>Set<CustomerRelationship>();
    public DbSet<ConsentEvent> ConsentEvents=>Set<ConsentEvent>();
    public DbSet<BusinessService> BusinessServices=>Set<BusinessService>();
    public DbSet<FieldDefinition> FieldDefinitions=>Set<FieldDefinition>();
    public DbSet<ServiceFieldDefinition> ServiceFieldDefinitions=>Set<ServiceFieldDefinition>();
    public DbSet<ServiceVisitFieldValue> ServiceVisitFields=>Set<ServiceVisitFieldValue>();
    public DbSet<ServiceVisit> Visits=>Set<ServiceVisit>();
    public DbSet<VisitFieldValue> VisitFields=>Set<VisitFieldValue>();
    public DbSet<ReminderPreference> ReminderPreferences=>Set<ReminderPreference>();
    public DbSet<VisitDueOverride> DueOverrides=>Set<VisitDueOverride>();
    public DbSet<WorkInterval> WorkIntervals=>Set<WorkInterval>();
    public DbSet<Holiday> Holidays=>Set<Holiday>();
    public DbSet<Booking> Bookings=>Set<Booking>();
    public DbSet<CapacityWatch> CapacityWatches=>Set<CapacityWatch>();
    public DbSet<BookingEvent> BookingEvents=>Set<BookingEvent>();
    public DbSet<Notification> Notifications=>Set<Notification>();
    public static DbContextOptionsBuilder<OperationsDbContext> Configure(DbContextOptionsBuilder<OperationsDbContext> builder,string connection)=>builder.UseNpgsql(connection,options=>options.MigrationsHistoryTable("__PerTimeOperationsMigrationsHistory"));
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasDefaultSchema("pertime");
        m.Entity<Account>(b=>{
            b.ToTable("accounts",t=>t.HasCheckConstraint("ck_account_mobile","\"Mobile\" ~ '^[+]989[0-9]{9}$'"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Mobile).HasMaxLength(13).IsRequired();b.HasIndex(x=>x.Mobile).IsUnique();b.Property(x=>x.DisplayName).HasMaxLength(120).IsRequired();
        });
        m.Entity<AccountRole>(b=>{
            b.ToTable("account_roles",t=>t.HasCheckConstraint("ck_account_role","\"Role\" IN ('customer','provider','admin')"));
            b.HasKey(x=>new{x.AccountId,x.Role});b.Property(x=>x.Role).HasMaxLength(20);b.HasOne<Account>().WithMany().HasForeignKey(x=>x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<InitialAdminAudit>(b=>{
            b.ToTable("initial_admin_audit",t=>t.HasCheckConstraint("ck_initial_admin_singleton","\"Id\" = 1"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<AccountSession>(b=>{
            b.ToTable("account_sessions",t=>t.HasCheckConstraint("ck_account_session_dates","\"ExpiresUtc\" > \"IssuedUtc\" AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\")"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Role).HasMaxLength(20);b.Property(x=>x.TokenDigest).HasMaxLength(64).IsRequired();
            b.HasIndex(x=>x.TokenDigest).IsUnique();b.HasIndex(x=>new{x.AccountId,x.ExpiresUtc});
            b.HasOne<AccountRole>().WithMany().HasForeignKey(x=>new{x.AccountId,x.Role}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<CustomerCheckIn>(b=>{
            b.ToTable("customer_check_ins",t=>{
                t.HasCheckConstraint("ck_check_in_dates","\"ExpiresUtc\" > \"IssuedUtc\" AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\") AND (\"RedeemedUtc\" IS NULL OR (\"RedeemedUtc\" >= \"IssuedUtc\" AND \"RedeemedUtc\" < \"ExpiresUtc\"))");
                t.HasCheckConstraint("ck_check_in_redeemed","(\"RedeemedUtc\" IS NULL) = (\"RedeemedByAccountId\" IS NULL) AND (\"RedeemedUtc\" IS NULL OR \"RevokedUtc\" IS NULL)");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.TokenDigest).HasMaxLength(64).IsRequired();b.HasIndex(x=>x.TokenDigest).IsUnique();
            b.HasIndex(x=>new{x.BusinessId,x.CustomerRelationshipId,x.ExpiresUtc});
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.CustomerRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.RedeemedByAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<MembershipInvitation>(b=>{
            b.ToTable("membership_invitations",t=>{
                t.HasCheckConstraint("ck_membership_invite_dates","\"ExpiresUtc\" = \"IssuedUtc\" + interval '2 minutes' AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\") AND (\"RedeemedUtc\" IS NULL OR (\"RedeemedUtc\" >= \"IssuedUtc\" AND \"RedeemedUtc\" < \"ExpiresUtc\"))");
                t.HasCheckConstraint("ck_membership_invite_redeemed","(\"RedeemedUtc\" IS NULL) = (\"RedeemedByAccountId\" IS NULL) AND (\"RedeemedUtc\" IS NULL) = (\"RedeemedRelationshipId\" IS NULL) AND (\"RedeemedUtc\" IS NULL OR \"RevokedUtc\" IS NULL)");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.TokenDigest).HasMaxLength(64).IsRequired();b.HasIndex(x=>x.TokenDigest).IsUnique();
            b.HasIndex(x=>new{x.BusinessId,x.ExpiresUtc});
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.ProviderAccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.RedeemedByAccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.RedeemedRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SubscriptionPlan>(b=>{
            b.ToTable("subscription_plans",t=>{
                t.HasCheckConstraint("ck_plan_duration","\"DurationDays\" BETWEEN 1 AND 3650");
                t.HasCheckConstraint("ck_plan_price","\"PriceRial\" >= 0");
                t.HasCheckConstraint("ck_plan_dates","\"UpdatedUtc\" >= \"CreatedUtc\"");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.Name).HasMaxLength(120).IsRequired();b.HasIndex(x=>x.Name).IsUnique();
        });
        m.Entity<PaymentIntent>(b=>{
            b.ToTable("payment_intents",t=>{
                t.HasCheckConstraint("ck_payment_intent_amount","\"AmountRial\" > 0");
                t.HasCheckConstraint("ck_payment_intent_purpose","(\"Purpose\" = 'wallet' AND \"PlanId\" IS NULL AND \"PlanName\" IS NULL AND \"DurationDays\" IS NULL) OR (\"Purpose\" = 'subscription' AND \"PlanId\" IS NOT NULL AND \"PlanName\" IS NOT NULL AND \"DurationDays\" IS NOT NULL AND \"DurationDays\" BETWEEN 1 AND 3650)");
                t.HasCheckConstraint("ck_payment_intent_state","(\"State\" = 'created' AND \"Authority\" IS NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NULL) OR (\"State\" = 'bound' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NULL) OR (\"State\" = 'settled' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NOT NULL AND \"SettledUtc\" IS NOT NULL AND \"SettledUtc\" >= \"CreatedUtc\" AND \"FailedUtc\" IS NULL) OR (\"State\" = 'failed' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NOT NULL AND \"FailedUtc\" >= \"CreatedUtc\")");
            });
            b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.BusinessId,x.Id});
            b.Property(x=>x.Purpose).HasMaxLength(16);b.Property(x=>x.State).HasMaxLength(16);
            b.Property(x=>x.Gateway).HasMaxLength(80);b.Property(x=>x.Authority).HasMaxLength(200);b.Property(x=>x.VerifiedReference).HasMaxLength(200);
            b.Property(x=>x.PlanName).HasMaxLength(120);b.HasIndex(x=>new{x.BusinessId,x.RequestId}).IsUnique();
            b.HasIndex(x=>new{x.Gateway,x.Authority}).IsUnique().HasFilter("\"Authority\" IS NOT NULL");
            b.HasIndex(x=>new{x.Gateway,x.VerifiedReference}).IsUnique().HasFilter("\"VerifiedReference\" IS NOT NULL");
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.OwnerAccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x=>x.PlanId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SandboxGatewayTransaction>(b=>{
            b.ToTable("sandbox_gateway_transactions",t=>{
                t.HasCheckConstraint("ck_sandbox_amount","\"AmountRial\" > 0");
                t.HasCheckConstraint("ck_sandbox_state","(\"State\"='pending' AND \"Reference\" IS NULL AND \"DecidedUtc\" IS NULL) OR (\"State\"='paid' AND \"Reference\" IS NOT NULL AND \"DecidedUtc\" IS NOT NULL AND \"DecidedUtc\">=\"CreatedUtc\") OR (\"State\"='failed' AND \"Reference\" IS NULL AND \"DecidedUtc\" IS NOT NULL AND \"DecidedUtc\">=\"CreatedUtc\")");
            });
            b.HasKey(x=>x.PaymentIntentId);b.Property(x=>x.Authority).HasMaxLength(200);
            b.Property(x=>x.Reference).HasMaxLength(200);b.Property(x=>x.State).HasMaxLength(16);
            b.HasIndex(x=>x.Authority).IsUnique();b.HasIndex(x=>x.Reference).IsUnique().HasFilter("\"Reference\" IS NOT NULL");
            b.HasOne<PaymentIntent>().WithMany().HasForeignKey(x=>x.PaymentIntentId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<BusinessSubscription>(b=>{
            b.ToTable("business_subscriptions",t=>{
                t.HasCheckConstraint("ck_subscription_dates","\"EndsUtc\" > \"StartsUtc\" AND \"StartsUtc\" >= \"CreatedUtc\"");
                t.HasCheckConstraint("ck_subscription_duration","\"DurationDays\" BETWEEN 1 AND 3650");
                t.HasCheckConstraint("ck_subscription_price","\"PriceRial\" >= 0");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.PlanName).HasMaxLength(120).IsRequired();
            b.HasIndex(x=>new{x.BusinessId,x.RequestId}).IsUnique();b.HasIndex(x=>new{x.BusinessId,x.EndsUtc});
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x=>x.PlanId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.GrantedByAccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>x.VerifiedPaymentIntentId).IsUnique().HasFilter("\"VerifiedPaymentIntentId\" IS NOT NULL");
            b.HasOne<PaymentIntent>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.VerifiedPaymentIntentId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<VerifiedWalletPayment>(b=>{
            b.ToTable("verified_wallet_payments",t=>t.HasCheckConstraint("ck_wallet_payment_amount","\"AmountRial\" > 0"));
            b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.BusinessId,x.Id});
            b.Property(x=>x.Gateway).HasMaxLength(80).IsRequired();b.Property(x=>x.Reference).HasMaxLength(200).IsRequired();
            b.HasIndex(x=>new{x.Gateway,x.Reference}).IsUnique();
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SmsWalletEntry>(b=>{
            b.ToTable("sms_wallet_entries",t=>{
                t.HasCheckConstraint("ck_wallet_entry_amount","\"AmountRial\" > 0 AND \"BalanceAfterRial\" >= 0 AND \"Sequence\" > 0");
                t.HasCheckConstraint("ck_wallet_entry_kind","(\"Kind\" = 'credit' AND \"VerifiedPaymentId\" IS NOT NULL AND \"VerifiedPaymentId\" = \"SourceId\") OR (\"Kind\" = 'debit' AND \"VerifiedPaymentId\" IS NULL)");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.Kind).HasMaxLength(8).IsRequired();
            b.HasIndex(x=>new{x.BusinessId,x.Sequence}).IsUnique();b.HasIndex(x=>new{x.BusinessId,x.SourceId}).IsUnique();
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<VerifiedWalletPayment>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.VerifiedPaymentId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SmsTariffRevision>(b=>{
            b.ToTable("sms_tariff_revisions",t=>t.HasCheckConstraint("ck_sms_tariff_positive","\"AmountRial\" > 0"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).UseIdentityByDefaultColumn();
            b.HasAlternateKey(x=>new{x.Id,x.AmountRial});
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.UpdatedByAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SmsDelivery>(b=>{
            b.ToTable("sms_deliveries",t=>{
                t.HasCheckConstraint("ck_sms_status_observation","(\"LastStatusCode\" IS NULL OR (\"LastStatusCheckUtc\" IS NOT NULL AND \"LastStatusCode\" BETWEEN 0 AND 1000)) AND (\"LastStatusCheckUtc\" IS NULL OR \"LastStatusCheckUtc\" >= \"CreatedUtc\")");
                t.HasCheckConstraint("ck_sms_delivery_charge","\"ChargeRial\" > 0 AND \"LocalId\" > 0");
                t.HasCheckConstraint("ck_sms_delivery_state","(\"State\" IN ('sending','unknown') AND \"ProviderMessageId\" IS NULL AND \"CompletedUtc\" IS NULL) OR (\"State\" = 'accepted' AND \"ProviderMessageId\" IS NOT NULL AND \"ProviderMessageId\" > 0 AND \"CompletedUtc\" IS NOT NULL AND \"CompletedUtc\" >= \"CreatedUtc\")");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.LocalId).UseIdentityByDefaultColumn();b.Property(x=>x.State).HasMaxLength(16);
            b.HasIndex(x=>x.LocalId).IsUnique();b.HasIndex(x=>x.NotificationId).IsUnique();
            b.HasIndex(x=>x.ProviderMessageId).IsUnique().HasFilter("\"ProviderMessageId\" IS NOT NULL");
            b.HasIndex(x=>new{x.BusinessId,x.State});
            b.HasIndex(x=>new{x.State,x.CreatedUtc,x.LastStatusCheckUtc});
            b.HasOne<SmsTariffRevision>().WithMany().HasForeignKey(x=>new{x.TariffRevisionId,x.ChargeRial}).HasPrincipalKey(x=>new{x.Id,x.AmountRial}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Notification>().WithMany().HasForeignKey(x=>x.NotificationId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.RecipientAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SupportTicket>(b=>{
            b.ToTable("support_tickets",t=>{
                t.HasCheckConstraint("ck_support_ticket_role","\"RequesterRole\" IN ('customer','provider')");
                t.HasCheckConstraint("ck_support_ticket_status","\"Status\" IN ('open','in_progress','resolved','closed')");
                t.HasCheckConstraint("ck_support_ticket_dates","\"UpdatedUtc\" >= \"CreatedUtc\"");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.RequesterRole).HasMaxLength(16);b.Property(x=>x.Subject).HasMaxLength(160).IsRequired();b.Property(x=>x.Status).HasMaxLength(20);
            b.HasIndex(x=>new{x.RequesterAccountId,x.RequesterRole,x.RequestId}).IsUnique();b.HasIndex(x=>new{x.Status,x.UpdatedUtc});
            b.HasOne<AccountRole>().WithMany().HasForeignKey(x=>new{x.RequesterAccountId,x.RequesterRole}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SupportMessage>(b=>{
            b.ToTable("support_messages",t=>t.HasCheckConstraint("ck_support_message_role","\"ActorRole\" IN ('customer','provider','admin')"));
            b.HasKey(x=>x.Id);b.Property(x=>x.ActorRole).HasMaxLength(16);b.Property(x=>x.Body).HasMaxLength(4000).IsRequired();
            b.HasIndex(x=>new{x.TicketId,x.RequestId}).IsUnique();b.HasIndex(x=>new{x.TicketId,x.CreatedUtc});
            b.HasOne<SupportTicket>().WithMany().HasForeignKey(x=>x.TicketId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<AccountRole>().WithMany().HasForeignKey(x=>new{x.ActorAccountId,x.ActorRole}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<PlatformSettings>(b=>{
            b.ToTable("platform_settings",t=>t.HasCheckConstraint("ck_platform_settings","\"Id\" = 1 AND \"DefaultReminderLeadDays\" BETWEEN 1 AND 30"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.UpdatedByAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ServiceCategory>(b=>{
            b.ToTable("categories",t=>{t.HasCheckConstraint("ck_category_parent","\"ParentId\" IS NULL OR \"ParentId\" <> \"Id\"");t.HasCheckConstraint("ck_category_interval","\"DefaultIntervalDays\" IS NULL OR \"DefaultIntervalDays\" BETWEEN 1 AND 3650");});
            b.HasKey(x=>x.Id);b.Property(x=>x.Name).HasMaxLength(120).IsRequired();b.HasIndex(x=>x.Name).IsUnique();b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x=>x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<Business>(b=>{
            b.ToTable("businesses",t=>{t.HasCheckConstraint("ck_business_slot_minutes","\"BookingSlotMinutes\" BETWEEN 5 AND 240");t.HasCheckConstraint("ck_business_capacity","\"BookingCapacity\" BETWEEN 1 AND 100");t.HasCheckConstraint("ck_business_coordinates","(\"Latitude\" IS NULL AND \"Longitude\" IS NULL) OR (\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180 AND \"Latitude\" IS NOT NULL AND \"Longitude\" IS NOT NULL)");});
            b.Property(x=>x.BookingCapacity).HasDefaultValue(1);
            b.Property(x=>x.BookingSlotMinutes).HasDefaultValue(BookingAvailability.DefaultSlotMinutes);
            b.Property(x=>x.ContactFirstName).HasMaxLength(120).HasDefaultValue("");b.Property(x=>x.ContactLastName).HasMaxLength(120).HasDefaultValue("");
            b.HasIndex(x=>new{x.OwnerAccountId,x.CreationRequestId}).IsUnique().HasFilter("\"CreationRequestId\" IS NOT NULL");
            b.HasKey(x=>x.Id);b.Property(x=>x.Name).HasMaxLength(120).IsRequired();b.Property(x=>x.Province).HasMaxLength(120);b.Property(x=>x.City).HasMaxLength(120);b.Property(x=>x.Address).HasMaxLength(500);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.OwnerAccountId).OnDelete(DeleteBehavior.Restrict);b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<BusinessPhoto>(b=>{
            b.ToTable("business_photos",t=>t.HasCheckConstraint("ck_business_photo_bytes","octet_length(\"Jpeg\") BETWEEN 3 AND 1048576"));
            b.HasKey(x=>x.BusinessId);b.Property(x=>x.Jpeg).IsRequired();
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<CustomerSavedBusiness>(b=>{
            b.ToTable("customer_saved_businesses");
            b.HasKey(x=>new{x.AccountId,x.BusinessId});
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.AccountId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<CustomerRelationship>(b=>{
            b.ToTable("customer_relationships",t=>{
                t.HasCheckConstraint("ck_relationship_direction","\"Direction\" IN ('provider','customer') AND (\"Direction\" <> 'customer' OR \"CustomerAccountId\" IS NOT NULL)");
                t.HasCheckConstraint("ck_relationship_mobile","\"Mobile\" ~ '^[+]989[0-9]{9}$'");
                t.HasCheckConstraint("ck_relationship_consent","\"ConsentState\" IN ('pending','granted','revoked','rejected') AND (\"ConsentState\" <> 'granted' OR (\"CustomerAccountId\" IS NOT NULL AND \"ConsentedUtc\" IS NOT NULL))");
            });
            b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.BusinessId,x.Id});b.Property(x=>x.Mobile).HasMaxLength(13);b.Property(x=>x.DisplayName).HasMaxLength(120);b.Property(x=>x.ConsentState).HasMaxLength(16);b.Property(x=>x.Direction).HasMaxLength(8).HasDefaultValue("provider");
            b.HasIndex(x=>new{x.BusinessId,x.Mobile}).IsUnique();b.HasIndex(x=>new{x.BusinessId,x.CustomerAccountId}).IsUnique().HasFilter("\"CustomerAccountId\" IS NOT NULL");b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);b.HasOne<Account>().WithMany().HasForeignKey(x=>x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ConsentEvent>(b=>{
            b.ToTable("consent_events",t=>t.HasCheckConstraint("ck_consent_event_state","\"State\" IN ('pending','granted','rejected','revoked')"));
            b.HasKey(x=>x.Id);b.Property(x=>x.State).HasMaxLength(16);b.HasIndex(x=>new{x.CustomerRelationshipId,x.CreatedUtc});
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.CustomerRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.ActorAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<BusinessService>(b=>{
            b.ToTable("business_services",t=>{t.HasCheckConstraint("ck_service_interval","\"IntervalDays\" BETWEEN 1 AND 3650");t.HasCheckConstraint("ck_service_booking_duration","\"DurationMinutes\" IS NULL OR \"DurationMinutes\" BETWEEN 5 AND 240");t.HasCheckConstraint("ck_service_recurrence_unit","(\"RecurrenceUnit\" IN ('day','hour') AND \"IntervalDays\" BETWEEN 1 AND 3650) OR (\"RecurrenceUnit\"='month' AND \"IntervalDays\" BETWEEN 1 AND 120) OR (\"RecurrenceUnit\"='year' AND \"IntervalDays\" BETWEEN 1 AND 10)");});
            b.Property(x=>x.RecurrenceUnit).HasMaxLength(8);
            b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.BusinessId,x.Id});b.Property(x=>x.Name).HasMaxLength(120);b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<FieldDefinition>(b=>{
            b.ToTable("field_definitions",t=>{t.HasCheckConstraint("ck_field_type","\"Type\" IN ('text','number','select')");t.HasCheckConstraint("ck_field_version","\"Version\" >= 1");t.HasCheckConstraint("ck_field_options","jsonb_typeof(\"OptionsJson\") = 'array'");});
            b.HasKey(x=>x.Id);b.Property(x=>x.Label).HasMaxLength(120);b.Property(x=>x.Type).HasMaxLength(16);b.Property(x=>x.OptionsJson).HasColumnType("jsonb");
            b.HasIndex(x=>new{x.CategoryId,x.Label,x.Version}).IsUnique();b.HasIndex(x=>new{x.CategoryId,x.Label}).IsUnique().HasFilter("\"IsActive\" = TRUE");b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ServiceFieldDefinition>(b=>{
            b.ToTable("service_field_definitions",t=>{t.HasCheckConstraint("ck_service_field_type","\"Type\" IN ('text','number','select')");t.HasCheckConstraint("ck_service_field_options","jsonb_typeof(\"OptionsJson\") = 'array'");});
            b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.BusinessServiceId,x.Id});b.Property(x=>x.Label).HasMaxLength(120);b.Property(x=>x.Type).HasMaxLength(16);b.Property(x=>x.OptionsJson).HasColumnType("jsonb");
            b.HasIndex(x=>new{x.BusinessServiceId,x.Label}).IsUnique();b.HasOne<BusinessService>().WithMany().HasForeignKey(x=>x.BusinessServiceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ServiceVisit>(b=>{
            b.ToTable("visits",t=>{t.HasCheckConstraint("ck_visit_dates","((\"RecurrenceUnit\"='hour' AND \"RecurrenceUnit\" IS NOT NULL AND \"VisitedAtUtc\" IS NOT NULL AND \"BaseDueAtUtc\" IS NOT NULL AND \"ProviderDueAtUtc\" IS NOT NULL AND \"BaseDueAtUtc\">\"VisitedAtUtc\" AND \"ProviderDueAtUtc\">\"VisitedAtUtc\" AND \"BaseDue\">=\"VisitedOn\" AND \"ProviderDue\">=\"VisitedOn\") OR (\"RecurrenceUnit\" IS DISTINCT FROM 'hour' AND \"VisitedAtUtc\" IS NULL AND \"BaseDueAtUtc\" IS NULL AND \"ProviderDueAtUtc\" IS NULL AND \"BaseDue\">\"VisitedOn\" AND \"ProviderDue\">\"VisitedOn\"))");t.HasCheckConstraint("ck_visit_recurrence_snapshot","((\"RecurrenceUnit\" IS NULL AND \"RecurrenceCount\" IS NULL) OR (\"RecurrenceUnit\" IS NOT NULL AND \"RecurrenceCount\" IS NOT NULL AND ((\"RecurrenceUnit\" IN ('day','hour') AND \"RecurrenceCount\" BETWEEN 1 AND 3650) OR (\"RecurrenceUnit\"='month' AND \"RecurrenceCount\" BETWEEN 1 AND 120) OR (\"RecurrenceUnit\"='year' AND \"RecurrenceCount\" BETWEEN 1 AND 10))))");});
            b.Property(x=>x.RecurrenceUnit).HasMaxLength(8);
            b.HasKey(x=>x.Id);b.Property(x=>x.ServiceName).HasMaxLength(120);b.Property(x=>x.Note).HasMaxLength(1000);
            b.HasAlternateKey(x=>new{x.BusinessServiceId,x.Id});
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.CustomerRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<BusinessService>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.BusinessServiceId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>new{x.BusinessId,x.ProviderDue});b.HasIndex(x=>new{x.BusinessId,x.CustomerRelationshipId,x.VisitedOn});
            b.HasIndex(x=>new{x.BusinessId,x.CustomerRelationshipId,x.BusinessServiceId,x.VisitedOn,x.CreatedUtc,x.Id})
                .IsDescending(false,false,false,true,true,true).HasDatabaseName("ix_visits_latest_lookup");
            b.HasIndex(x=>new{x.ProviderDue,x.Id}).HasDatabaseName("ix_visits_worker_cursor");
            b.HasIndex(x=>new{x.BusinessId,x.CreationRequestId}).IsUnique().HasFilter("\"CreationRequestId\" IS NOT NULL");
        });
        m.Entity<VisitFieldValue>(b=>{
            b.ToTable("visit_field_values",t=>t.HasCheckConstraint("ck_snapshot_version","\"DefinitionVersion\" >= 1 AND jsonb_typeof(\"OptionsJson\") = 'array'"));
            b.HasKey(x=>new{x.VisitId,x.DefinitionId});b.Property(x=>x.Label).HasMaxLength(120);b.Property(x=>x.Type).HasMaxLength(16);b.Property(x=>x.Value).HasMaxLength(200);b.Property(x=>x.OptionsJson).HasColumnType("jsonb");
            b.HasOne<ServiceVisit>().WithMany().HasForeignKey(x=>x.VisitId).OnDelete(DeleteBehavior.Restrict);b.HasOne<FieldDefinition>().WithMany().HasForeignKey(x=>x.DefinitionId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ServiceVisitFieldValue>(b=>{
            b.ToTable("service_visit_field_values",t=>t.HasCheckConstraint("ck_service_snapshot_options","jsonb_typeof(\"OptionsJson\") = 'array'"));
            b.HasKey(x=>new{x.VisitId,x.DefinitionId});b.Property(x=>x.Label).HasMaxLength(120);b.Property(x=>x.Type).HasMaxLength(16);b.Property(x=>x.Value).HasMaxLength(200);b.Property(x=>x.OptionsJson).HasColumnType("jsonb");
            b.HasOne<ServiceVisit>().WithMany().HasForeignKey(x=>new{x.BusinessServiceId,x.VisitId}).HasPrincipalKey(x=>new{x.BusinessServiceId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ServiceFieldDefinition>().WithMany().HasForeignKey(x=>new{x.BusinessServiceId,x.DefinitionId}).HasPrincipalKey(x=>new{x.BusinessServiceId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ReminderPreference>(b=>{
            b.ToTable("reminder_preferences",t=>t.HasCheckConstraint("ck_reminder_preferences","\"Weekdays\" BETWEEN 0 AND 127 AND (\"LeadDays\" IS NULL OR \"LeadDays\" BETWEEN 1 AND 30)"));
            b.HasKey(x=>x.CustomerRelationshipId);b.HasOne<CustomerRelationship>().WithOne().HasForeignKey<ReminderPreference>(x=>x.CustomerRelationshipId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<VisitDueOverride>(b=>{
            b.ToTable("visit_due_overrides");b.HasKey(x=>new{x.VisitId,x.AccountId});b.HasOne<ServiceVisit>().WithMany().HasForeignKey(x=>x.VisitId).OnDelete(DeleteBehavior.Restrict);b.HasOne<Account>().WithMany().HasForeignKey(x=>x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<WorkInterval>(b=>{
            b.ToTable("work_intervals",t=>t.HasCheckConstraint("ck_work_interval","\"Weekday\" BETWEEN 0 AND 6 AND \"Ordinal\" BETWEEN 1 AND 2 AND \"Start\" < \"End\""));
            b.Property(x=>x.IsActive).HasDefaultValue(true);b.HasKey(x=>x.Id);b.HasIndex(x=>new{x.BusinessId,x.Weekday,x.Ordinal}).IsUnique();b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<Holiday>(b=>{b.ToTable("holidays");b.Property(x=>x.IsActive).HasDefaultValue(true);b.HasKey(x=>new{x.BusinessId,x.Date});b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);});
        m.Entity<Booking>(b=>{
            b.ToTable("bookings",t=>{t.HasCheckConstraint("ck_booking_status","\"Status\" IN ('pending','accepted','rejected','cancelled')");t.HasCheckConstraint("ck_booking_time","\"Start\" < \"End\"");});
            b.HasKey(x=>x.Id);b.Property(x=>x.Status).HasMaxLength(16);
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.CustomerRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<BusinessService>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.BusinessServiceId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>new{x.BusinessId,x.Date,x.Status,x.Start,x.End});
        });
        m.Entity<CapacityWatch>(b=>{
            b.ToTable("capacity_watches",t=>{
                t.HasCheckConstraint("ck_capacity_watch_time","\"Start\" < \"End\"");
                t.HasCheckConstraint("ck_capacity_watch_fulfilled","\"FulfilledUtc\" IS NULL OR (\"FulfilledUtc\" >= \"CreatedUtc\" AND NOT \"IsActive\")");
            });
            b.HasKey(x=>x.Id);
            b.HasIndex(x=>new{x.CustomerAccountId,x.BusinessId,x.BusinessServiceId,x.Date,x.Start,x.End}).IsUnique().HasFilter("\"IsActive\" AND \"FulfilledUtc\" IS NULL");
            b.HasIndex(x=>new{x.IsActive,x.Date});
            b.HasOne<CustomerRelationship>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.CustomerRelationshipId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<BusinessService>().WithMany().HasForeignKey(x=>new{x.BusinessId,x.BusinessServiceId}).HasPrincipalKey(x=>new{x.BusinessId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<BookingEvent>(b=>{
            b.ToTable("booking_events");b.HasKey(x=>x.Id);b.Property(x=>x.Action).HasMaxLength(40);b.HasOne<Booking>().WithMany().HasForeignKey(x=>x.BookingId).OnDelete(DeleteBehavior.Restrict);b.HasOne<Account>().WithMany().HasForeignKey(x=>x.ActorAccountId).OnDelete(DeleteBehavior.Restrict);b.HasIndex(x=>new{x.BookingId,x.CreatedUtc});
        });
        m.Entity<Notification>(b=>{
            b.ToTable("notifications");b.HasKey(x=>x.Id);b.Property(x=>x.SourceKey).HasMaxLength(200);b.Property(x=>x.Kind).HasMaxLength(40);b.Property(x=>x.Message).HasMaxLength(500);
            b.HasOne<Account>().WithMany().HasForeignKey(x=>x.RecipientAccountId).OnDelete(DeleteBehavior.Restrict);b.HasOne<Business>().WithMany().HasForeignKey(x=>x.BusinessId).OnDelete(DeleteBehavior.Restrict);b.HasIndex(x=>new{x.RecipientAccountId,x.SourceKey}).IsUnique();b.HasIndex(x=>new{x.RecipientAccountId,x.CreatedUtc});
        });
    }
}
public sealed class OperationsDesignFactory:IDesignTimeDbContextFactory<OperationsDbContext>
{
    public OperationsDbContext CreateDbContext(string[] args)
    {
        // Used for generating migrations; actual migration execution requires an explicit local connection.
        var connection=Environment.GetEnvironmentVariable("ConnectionStrings__PerTime")??"Host=127.0.0.1;Database=pertime_design;Username=pertime";
        return new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
    }
}
