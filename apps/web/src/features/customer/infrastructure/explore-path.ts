import type { ExploreCursor } from '../domain/explore-model';
export function explorePath(query:string,category:string,savedOnly:boolean,cursor:ExploreCursor|null,size=12):string{
  const args=new URLSearchParams({size:String(size)});
  if(query.trim())args.set('query',query.trim());
  if(category)args.set('category',category);
  if(savedOnly)args.set('savedOnly','true');
  if(cursor){args.set('afterId',String(cursor.id));args.set('afterMember',String(cursor.isMember));}
  return '/customer/explore?'+args.toString();
}
