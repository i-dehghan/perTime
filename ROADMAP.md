# PerTime roadmap

Angular PWA is the active delivery platform; Flutter is paused. Product delivers
separate Persian customer, business and management portals. The local workspace
is restricted to Development; real data and production auth require Phase II.

## I — Connected product and acceptance
24. Provider dashboard and custom fields.
25. Customer dashboard and service history.
26. Recurring due-date calculation, preferences and override.
27. Working hours, breaks and holidays.
28. Appointment requests, approval, rejection, cancellation and rescheduling.
29. Internal notifications and local reminder generation.
30. Connected dark RTL admin panel.
31. Product routes, visual cleanup, connected browser acceptance.

## II — Production foundations
32. PostgreSQL domain models and additive migrations.
33. Real OTP, authentication, sessions and authorization.
34. Unique customer accounts, consent and business relationships.
35. Tenant isolation.
36. Recurring service engine.
37. Durable background reminders and deduplication.
38. Booking engine, capacity and conflict protection.
39. Secure customer identification QR code.

## III — Commercial and operations
40. Subscriptions and duration plans.
41. SMS wallet.
42. Real SMS integration (approval required).
43. Subscription and SMS-package payment gateway (approval required).
44. Ticketing and support.
45. Reporting.
46. Central management and oversight.
47. Available capacity notifications.

## IV — Release readiness
48. Full Figma fidelity.
49. PWA completion.
50. Unit, integration and E2E suite.
51. Security and privacy.
52. Performance.
53. Docker, CI/CD and release infrastructure.
54. Monitoring, backup and error management.
55. Beta.
56. Official 1.0 readiness; production deployment requires explicit approval.

Direct customer-business chat and native Flutter are out of scope. Do not change
architecture or security policy, incur costs, send real SMS, perform destructive
migrations or merge/deploy production without the required approval.
