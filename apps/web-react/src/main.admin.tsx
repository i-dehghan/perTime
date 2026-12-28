import { FixedPanel } from "./app/FixedPanel";
import { adminRoutes } from "./app/admin-routes";
import { bootstrap } from "./app/bootstrap";

bootstrap(<FixedPanel role="admin" route={adminRoutes()} />, "admin");
