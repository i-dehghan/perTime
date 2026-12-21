-- Synthetic acceptance data only. No real personal or financial data, no production migration.
-- Run through seed-synthetic-data.sh after both application migrations.
\set ON_ERROR_STOP on
\if :{?synthetic_seed_authorized}
    \if :synthetic_seed_authorized
    \else
        DO $$ BEGIN RAISE EXCEPTION 'Explicit synthetic seed opt-in required'; END $$;
    \endif
\else
DO $$ BEGIN RAISE EXCEPTION 'Use the guarded synthetic seed script'; END $$;
\endif
BEGIN;

DO $$
BEGIN
    IF current_database() !~ '^pertime_(test|sandbox)_[a-z0-9_]+$'
       OR inet_server_addr() IS DISTINCT FROM '127.0.0.1'::inet THEN
        RAISE EXCEPTION 'Refusing to seed a non-disposable or non-loopback database';
    END IF;
END $$;
-- Match the operator bootstrap lock; preserve pre-existing administrator and audit.
SELECT pg_advisory_xact_lock(706377241836001);

-- The administrator fixture is created in the same transaction, as the final seed marker.
-- Completed reruns do not restore changed categories, consent, bookings, or sample account data.
SELECT EXISTS (
    SELECT 1 FROM pertime.initial_admin_audit
    WHERE "Id"=1 AND "AccountId"='53300000-0000-4000-8000-000000000099'
) AS seed_already_applied \gset
\if :seed_already_applied
    \echo Synthetic data already installed; no existing rows changed.
\else
-- BEGIN ACCEPTANCE SEED BODY
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pertime.initial_admin_audit)
       OR EXISTS (SELECT 1 FROM pertime.account_roles WHERE "Role"='admin') THEN
        RAISE EXCEPTION 'Existing administrator or audit found; use a separate disposable database';
    END IF;
END $$;

CREATE TEMP TABLE seed_accounts (id uuid PRIMARY KEY, mobile text UNIQUE, display_name text, role_name text) ON COMMIT DROP;
INSERT INTO seed_accounts VALUES
    ('53300000-0000-4000-8000-000000000001','+989000001001','مشتری نمونه یک','customer'),
    ('53300000-0000-4000-8000-000000000002','+989000001002','مشتری نمونه دو','customer'),
    ('53300000-0000-4000-8000-000000000003','+989000001003','مشتری نمونه سه','customer'),
    ('53300000-0000-4000-8000-000000000004','+989000001004','مشتری نمونه چهار','customer'),
    ('53300000-0000-4000-8000-000000000101','+989000002001','مدیر نمونه تعمیرگاه','provider'),
    ('53300000-0000-4000-8000-000000000102','+989000002002','مدیر نمونه سرویس خودرو','provider'),
    ('53300000-0000-4000-8000-000000000103','+989000002003','مدیر نمونه آرایشگاه','provider'),
    ('53300000-0000-4000-8000-000000000104','+989000002004','مدیر نمونه سالن زیبایی','provider'),
    ('53300000-0000-4000-8000-000000000105','+989000002005','مدیر نمونه دندانپزشکی','provider'),
    ('53300000-0000-4000-8000-000000000106','+989000002006','مدیر نمونه فیزیوتراپی','provider'),
    ('53300000-0000-4000-8000-000000000099','+989000009999','مدیر سامانه نمونه','admin');
-- No conflict-updates. Any collision aborts and rolls the entire transaction back.
INSERT INTO pertime.accounts ("Id","Mobile","DisplayName","CreatedUtc")
SELECT id,mobile,display_name,now()-interval '400 days' FROM seed_accounts;
INSERT INTO pertime.account_roles ("AccountId","Role") SELECT id,role_name FROM seed_accounts;

-- PRD examples: automotive, beauty, medical with child categories and category-specific fields.
-- These recurrence intervals are example values for the acceptance dataset, not platform defaults.
CREATE TEMP TABLE seed_categories (key text PRIMARY KEY, parent_key text, title text, days int) ON COMMIT DROP;
INSERT INTO seed_categories VALUES
    ('auto',NULL,'خودرو',NULL),('beauty',NULL,'آرایشی',NULL),('medical',NULL,'پزشکی',NULL),
    ('repair','auto','تعمیرگاه خودرو',90),('oil','auto','تعویض روغن و سرویس دوره‌ای',90),
    ('barber','beauty','آرایشگاه',30),('salon','beauty','خدمات زیبایی',30),
    ('dental','medical','دندانپزشکی',180),('physio','medical','فیزیوتراپی',14);
INSERT INTO pertime.categories ("Id","ParentId","Name","DefaultIntervalDays","IsActive")
SELECT md5('pertime.synthetic.v1:category:'||key)::uuid,NULL,title,days,true
FROM seed_categories WHERE parent_key IS NULL;
INSERT INTO pertime.categories ("Id","ParentId","Name","DefaultIntervalDays","IsActive")
SELECT md5('pertime.synthetic.v1:category:'||key)::uuid,
       md5('pertime.synthetic.v1:category:'||parent_key)::uuid,title,days,true
FROM seed_categories WHERE parent_key IS NOT NULL;

CREATE TEMP TABLE seed_businesses (
    seq int PRIMARY KEY, key text UNIQUE, owner_id uuid, category_key text, title text, city text, capacity int
) ON COMMIT DROP;
INSERT INTO seed_businesses VALUES
    (1,'repair','53300000-0000-4000-8000-000000000101','repair','تعمیرگاه خودرو آفتاب (نمونه)','تهران',2),
    (2,'oil','53300000-0000-4000-8000-000000000102','oil','مرکز سرویس راه روشن (نمونه)','تهران',2),
    (3,'barber','53300000-0000-4000-8000-000000000103','barber','آرایشگاه سرو (نمونه)','تهران',3),
    (4,'salon','53300000-0000-4000-8000-000000000104','salon','سالن زیبایی مهتاب (نمونه)','تهران',3),
    (5,'dental','53300000-0000-4000-8000-000000000105','dental','مرکز دندانپزشکی بهار (نمونه)','تهران',1),
    (6,'physio','53300000-0000-4000-8000-000000000106','physio','مرکز فیزیوتراپی سپید (نمونه)','تهران',2);
INSERT INTO pertime.businesses ("Id","OwnerAccountId","CategoryId","Name","Province","City","Address","CreatedUtc",
                                "BookingCapacity","ContactFirstName","ContactLastName","CreationRequestId")
SELECT md5('pertime.synthetic.v1:business:'||key)::uuid,owner_id,
       md5('pertime.synthetic.v1:category:'||category_key)::uuid,title,'تهران',city,'نشانی غیرواقعی برای پذیرش نرم‌افزار',
       now()-interval '390 days',capacity,'مدیر','نمونه',md5('pertime.synthetic.v1:business-request:'||key)::uuid
FROM seed_businesses;

CREATE TEMP TABLE seed_services (business_key text, seq int, title text, days int, PRIMARY KEY (business_key,seq)) ON COMMIT DROP;
INSERT INTO seed_services VALUES
    ('repair',1,'بازدید دوره‌ای خودرو',90),('repair',2,'بازدید ترمز',180),
    ('oil',1,'تعویض روغن موتور',90),('oil',2,'تعویض فیلتر هوا',180),
    ('barber',1,'کوتاهی مو',30),('barber',2,'اصلاح و مرتب‌سازی ریش',14),
    ('salon',1,'کوتاهی و حالت‌دهی مو',30),('salon',2,'مراقبت عمومی مو',45),
    ('dental',1,'معاینه دوره‌ای',180),('dental',2,'بازدید دوره‌ای بهداشت دهان',180),
    ('physio',1,'جلسه عمومی فیزیوتراپی',14),('physio',2,'پیگیری و ارزیابی',30);
INSERT INTO pertime.business_services ("Id","BusinessId","CategoryId","Name","IntervalDays","IsActive")
SELECT md5('pertime.synthetic.v1:service:'||s.business_key||':'||s.seq)::uuid,
       md5('pertime.synthetic.v1:business:'||s.business_key)::uuid,
       md5('pertime.synthetic.v1:category:'||b.category_key)::uuid,s.title,s.days,true
FROM seed_services s JOIN seed_businesses b ON b.key=s.business_key;

CREATE TEMP TABLE seed_fields (category_key text, field_key text, label text, field_type text, required boolean, options jsonb, sample_value text, PRIMARY KEY(category_key,field_key)) ON COMMIT DROP;
INSERT INTO seed_fields VALUES
    ('repair','mileage','کیلومتر خودرو','number',true,'[]','46000'),
    ('repair','model','مدل خودرو','text',false,'[]','خودرو نمونه'),
    ('oil','mileage','کیلومتر خودرو','number',true,'[]','47000'),
    ('oil','grade','نوع روغن','select',false,'["10W-40","5W-30"]','10W-40'),
    ('barber','style','نوع کوتاهی مو','select',false,'["کلاسیک","ساده","مدرن"]','ساده'),
    ('salon','service','نوع مراقبت مو','text',false,'[]','مراقبت عمومی نمونه'),
    ('dental','kind','نوع مراجعه','select',false,'["معاینه عمومی","بازدید دوره‌ای"]','معاینه عمومی'),
    ('physio','session','شماره جلسه','number',false,'[]','1');
INSERT INTO pertime.field_definitions ("Id","CategoryId","Label","Type","Required","OptionsJson","Version","IsActive")
SELECT md5('pertime.synthetic.v1:field:'||category_key||':'||field_key)::uuid,
       md5('pertime.synthetic.v1:category:'||category_key)::uuid,label,field_type,required,options,1,true
FROM seed_fields;

-- Customer one has granted consent for all six businesses; each business has one other
-- customer and the repair shop has a separate pending request. All identities are fictional.
CREATE TEMP TABLE seed_relationships (business_key text, customer_id uuid, consent text, PRIMARY KEY(business_key,customer_id)) ON COMMIT DROP;
INSERT INTO seed_relationships
SELECT key,'53300000-0000-4000-8000-000000000001','granted' FROM seed_businesses;
INSERT INTO seed_relationships
SELECT key,('53300000-0000-4000-8000-'||lpad((((seq-1)%3)+2)::text,12,'0'))::uuid,'granted' FROM seed_businesses;
INSERT INTO seed_relationships VALUES ('repair','53300000-0000-4000-8000-000000000004','pending');
INSERT INTO pertime.customer_relationships ("Id","BusinessId","CustomerAccountId","Mobile","DisplayName","ConsentState","ConsentedUtc","CreatedUtc")
SELECT md5('pertime.synthetic.v1:relationship:'||r.business_key||':'||r.customer_id)::uuid,
       md5('pertime.synthetic.v1:business:'||r.business_key)::uuid,r.customer_id,a.mobile,a.display_name,r.consent,
       CASE WHEN r.consent='granted' THEN now()-interval '380 days' END,now()-interval '385 days'
FROM seed_relationships r JOIN seed_accounts a ON a.id=r.customer_id;
INSERT INTO pertime.consent_events ("Id","BusinessId","CustomerRelationshipId","ActorAccountId","State","CreatedUtc")
SELECT md5('pertime.synthetic.v1:consent-request:'||r.business_key||':'||r.customer_id)::uuid,
       md5('pertime.synthetic.v1:business:'||r.business_key)::uuid,
       md5('pertime.synthetic.v1:relationship:'||r.business_key||':'||r.customer_id)::uuid,b.owner_id,'pending',now()-interval '385 days'
FROM seed_relationships r JOIN seed_businesses b ON b.key=r.business_key;
INSERT INTO pertime.consent_events ("Id","BusinessId","CustomerRelationshipId","ActorAccountId","State","CreatedUtc")
SELECT md5('pertime.synthetic.v1:consent-grant:'||r.business_key||':'||r.customer_id)::uuid,
       md5('pertime.synthetic.v1:business:'||r.business_key)::uuid,
       md5('pertime.synthetic.v1:relationship:'||r.business_key||':'||r.customer_id)::uuid,r.customer_id,'granted',now()-interval '380 days'
FROM seed_relationships r WHERE consent='granted';

INSERT INTO pertime.reminder_preferences ("CustomerRelationshipId","Weekdays","Enabled","LeadDays","SmsEnabled")
SELECT md5('pertime.synthetic.v1:relationship:'||r.business_key||':'||r.customer_id)::uuid,127,true,3,false
FROM seed_relationships r WHERE consent='granted';
INSERT INTO pertime.customer_saved_businesses ("AccountId","BusinessId","IsSaved","UpdatedUtc")
SELECT '53300000-0000-4000-8000-000000000001',
       md5('pertime.synthetic.v1:business:'||key)::uuid,true,now()
FROM seed_businesses WHERE seq IN (1,3);

-- Two service visits per granted relationship, with historical snapshot values and a range of
-- upcoming/overdue dates relative to the installation date (not a fixed calendar month).
CREATE TEMP TABLE seed_visits AS
SELECT md5('pertime.synthetic.v1:visit:'||s.business_key||':'||s.seq||':'||r.customer_id)::uuid AS id,
       s.business_key,s.seq,s.title,s.days,r.customer_id,b.category_key,
       CASE WHEN r.customer_id='53300000-0000-4000-8000-000000000001'
            THEN (now() AT TIME ZONE 'Asia/Tehran')::date + (b.seq-2) + (s.seq-1)*2
            ELSE ((now() AT TIME ZONE 'Asia/Tehran')::date - b.seq
                 - CASE WHEN extract(dow FROM (now() AT TIME ZONE 'Asia/Tehran')::date - b.seq)=5 THEN 1 ELSE 0 END) + s.days
       END AS due_date
FROM seed_services s
JOIN seed_relationships r ON r.business_key=s.business_key AND r.consent='granted'
JOIN seed_businesses b ON b.key=s.business_key;
INSERT INTO pertime.visits ("Id","BusinessId","CustomerRelationshipId","BusinessServiceId","ServiceName",
                           "VisitedOn","BaseDue","ProviderDue","Note","CreatedUtc","CreationRequestId")
SELECT id,md5('pertime.synthetic.v1:business:'||business_key)::uuid,
       md5('pertime.synthetic.v1:relationship:'||business_key||':'||customer_id)::uuid,
       md5('pertime.synthetic.v1:service:'||business_key||':'||seq)::uuid,title,
       due_date-days,due_date,due_date,'یادداشت نمونه غیرواقعی',
       ((due_date-days)::timestamp+interval '12 hours') AT TIME ZONE 'Asia/Tehran',
       md5('pertime.synthetic.v1:visit-request:'||business_key||':'||seq||':'||customer_id)::uuid
FROM seed_visits;
INSERT INTO pertime.visit_field_values ("VisitId","DefinitionId","DefinitionVersion","Label","Type","Required","OptionsJson","Value")
SELECT v.id,md5('pertime.synthetic.v1:field:'||f.category_key||':'||f.field_key)::uuid,
       1,f.label,f.field_type,f.required,f.options,f.sample_value
FROM seed_visits v JOIN seed_fields f ON f.category_key=v.category_key;

-- Saturday=0, Thursday=5; Friday is closed. Work intervals support the seeded bookings.
INSERT INTO pertime.work_intervals ("Id","BusinessId","Weekday","Ordinal","Start","End","IsActive")
SELECT md5('pertime.synthetic.v1:hours:'||b.key||':'||d||':'||o)::uuid,
       md5('pertime.synthetic.v1:business:'||b.key)::uuid,d,o,
       CASE o WHEN 1 THEN '09:00'::time ELSE '15:00'::time END,
       CASE o WHEN 1 THEN '13:00'::time ELSE '19:00'::time END,true
FROM seed_businesses b CROSS JOIN generate_series(0,5) d CROSS JOIN generate_series(1,2) o;

-- Upcoming bookings are spaced by at least one day and never fall on Friday.
-- Secondary customers also have a historical accepted booking for their recent
-- service, so both weekly series in the admin dashboard have real fixture rows.
CREATE TEMP TABLE seed_bookings AS
SELECT md5('pertime.synthetic.v1:booking:'||b.key)::uuid AS id,
       b.key AS business_key,b.owner_id,
       '53300000-0000-4000-8000-000000000001'::uuid AS customer_id,
       (SELECT min(d::date) FROM generate_series(
           (now() AT TIME ZONE 'Asia/Tehran')::date+b.seq*3,
           (now() AT TIME ZONE 'Asia/Tehran')::date+b.seq*3+1,interval '1 day') d
        WHERE extract(dow FROM d)<>5) AS booking_date,
       '10:00'::time AS start_time,'10:30'::time AS end_time,
       CASE WHEN b.seq%2=0 THEN 'accepted' ELSE 'pending' END AS status,
       now() AS created_utc
FROM seed_businesses b
UNION ALL
SELECT md5('pertime.synthetic.v1:historical-booking:'||b.key)::uuid,b.key,b.owner_id,
       v.customer_id,v.due_date-v.days,
       ('09:00'::time+(b.seq-1)*interval '30 minutes'),
       ('09:30'::time+(b.seq-1)*interval '30 minutes'),
       'accepted',
       ((v.due_date-v.days-1)::timestamp+interval '12 hours') AT TIME ZONE 'Asia/Tehran'
FROM seed_businesses b JOIN seed_visits v ON v.business_key=b.key AND v.seq=1
AND v.customer_id<>'53300000-0000-4000-8000-000000000001';
INSERT INTO pertime.bookings ("Id","BusinessId","CustomerRelationshipId","BusinessServiceId","Date","Start","End","Status","CreatedUtc")
SELECT id,md5('pertime.synthetic.v1:business:'||business_key)::uuid,
       md5('pertime.synthetic.v1:relationship:'||business_key||':'||customer_id)::uuid,
       md5('pertime.synthetic.v1:service:'||business_key||':1')::uuid,booking_date,start_time,end_time,status,created_utc
FROM seed_bookings;
INSERT INTO pertime.booking_events ("Id","BookingId","ActorAccountId","Action","Date","Start","End","CreatedUtc")
SELECT md5('pertime.synthetic.v1:booking-created:'||id)::uuid,id,
       customer_id,'created',booking_date,start_time,end_time,created_utc
FROM seed_bookings;
INSERT INTO pertime.booking_events ("Id","BookingId","ActorAccountId","Action","Date","Start","End","CreatedUtc")
SELECT md5('pertime.synthetic.v1:booking-accepted:'||id)::uuid,id,
       owner_id,'accepted',booking_date,start_time,end_time,created_utc
FROM seed_bookings WHERE status='accepted';

-- No wallet credits, plan prices, SMS dispatches or real payment receipts are ever seeded.
-- Internal-only notices refer to actual synthetic booking records and do not enter SMS outbox.
INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc")
SELECT md5('pertime.synthetic.v1:booking-notice:'||b.key)::uuid,
       '53300000-0000-4000-8000-000000000001',md5('pertime.synthetic.v1:business:'||b.key)::uuid,
       'synthetic:booking:'||b.key,'booking',
       'نوبت نمونه در '||b.title||' ثبت شده است.',now()
FROM seed_businesses b;

-- Last write is the persistent installation marker, using the existing administrator audit.
INSERT INTO pertime.initial_admin_audit ("Id","AccountId","CreatedUtc")
VALUES (1,'53300000-0000-4000-8000-000000000099',now());
-- END ACCEPTANCE SEED BODY
\echo Synthetic acceptance catalog and accounts inserted.
\endif
COMMIT;
