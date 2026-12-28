import { FixedPanel } from "./app/FixedPanel";
import { providerRoutes } from "./app/provider-routes";
import { bootstrap } from "./app/bootstrap";

bootstrap(<FixedPanel role="provider" route={providerRoutes()} />, "provider");
