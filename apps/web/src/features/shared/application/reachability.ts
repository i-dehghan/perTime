export interface PublicStatus {ready?:boolean;workspace?:boolean;localAcceptance?:boolean}
export interface ReachabilityPort {status():Promise<PublicStatus>;probe():Promise<void>}
