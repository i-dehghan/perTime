export type ExploreId=number|string;
export interface ExploreBusiness {
  id:ExploreId; name:string; city:string; categoryId:ExploreId|null; categoryName:string|null;
  mainCategoryId:ExploreId|null; mainCategoryName:string|null; isMember:boolean; isSaved:boolean;
  hasPhoto:boolean; isMuted:boolean;
}
export interface ExploreCategory {id:ExploreId;name:string}
export interface ExplorePage {items:ExploreBusiness[];hasMore:boolean;categories:ExploreCategory[]}
export type ExploreCursor={id:ExploreId;isMember:boolean};

// Keep a deterministic cursor independent from display-side deduplication. Never
// derive it from a hidden/saved-only row or from the accumulated display list.
export function exploreCursor(page:ExplorePage):ExploreCursor|null {
  const last=page.items.at(-1);
  return last?{id:last.id,isMember:last.isMember}:null;
}
export function mergeExploreBusinesses(previous:readonly ExploreBusiness[], page:readonly ExploreBusiness[]):ExploreBusiness[] {
  const byId=new Map(previous.map(b=>[String(b.id),b]));
  for(const business of page)byId.set(String(business.id),business);
  // A membership can change between pages. Refresh the row if encountered again,
  // keep it unique, and ensure the granted members are still shown first.
  return [...byId.values()].sort((a,b)=>Number(b.isMember)-Number(a.isMember));
}
export function explorePath(query:string,category:string,savedOnly:boolean,cursor:ExploreCursor|null,size=12):string{
  const args=new URLSearchParams({size:String(size)});
  if(query.trim())args.set('query',query.trim());
  if(category)args.set('category',category);
  if(savedOnly)args.set('savedOnly','true');
  if(cursor){args.set('afterId',String(cursor.id));args.set('afterMember',String(cursor.isMember));}
  return '/customer/explore?'+args.toString();
}
