export interface RecentBooking {
  id:string; businessId:string; businessName:string; serviceName:string;
  date:string; start:string; end:string; status:string;
}
export interface RecentBookingPage {
  from:string; through:string; items:RecentBooking[]; hasMore:boolean;
}
const statusLabels:Readonly<Record<string,string>> = {
  pending:'در انتظار تأیید', accepted:'تأیید شده', rejected:'رد شده', cancelled:'لغو شده'
};
export function recentBookingStatus(status:string):string {return statusLabels[status]??'وضعیت نامشخص';}
