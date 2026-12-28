import { FixedPanel } from "./app/FixedPanel";
import { customerRoutes } from "./app/customer-routes";
import { bootstrap } from "./app/bootstrap";

bootstrap(<FixedPanel role="customer" route={customerRoutes()} />, "customer");
