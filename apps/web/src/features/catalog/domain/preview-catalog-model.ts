// Local preview model only. IDs are stable for the lifetime of the browser session.
export type PreviewEntry = { id: number; values: Record<string,string>; active: boolean; created: Date };
export type PreviewData = Record<string,PreviewEntry[]>;
export type DynamicField = { id:number; label:string; type:'text'|'number'|'select'; required:boolean; options:string[] };
export type FieldSnapshot = DynamicField & { value:string };
export function normalizeDigits(value:string):string {
  return value.replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d>='۰'?0x6f0:0x660)));
}
export function splitOptions(value:string):string[]{
  return [...new Set(value.split(/[،,;؛\n]/).map(s=>s.trim()).filter(Boolean))];
}
export function createPreviewData():PreviewData {
  const entry=(id:number,values:Record<string,string>):PreviewEntry=>({id,values,active:true,created:new Date()});
  return {
    categories:[entry(1,{name:'آرایشی و بهداشتی',parent:''}),entry(2,{name:'خدمات خودرو',parent:''})],
    services:[...['پیرایش مو','خدمات ناخن','خدمات ابرو'].map((name,i)=>entry(10+i,{name,category:'1'})),...['تعویض روغن','فیلتر روغن','فیلتر هوا','فیلتر کابین'].map((name,i)=>entry(20+i,{name,category:'2'}))],
    fields:[entry(30,{name:'کیلومتر فعلی',category:'2',type:'عددی',required:'خیر',options:''})]
  };
}
export function activeCategory(data:PreviewData,id:string):boolean {
  const seen=new Set<string>();
  while(id){
    if(seen.has(id))return false;
    seen.add(id);
    const row=(data['categories']??[]).find(x=>String(x.id)===id);
    if(!row?.active)return false;
    id=row.values['parent']??'';
  }
  return seen.size>0;
}
export function categoriesOf(data:PreviewData):PreviewEntry[]{
  return (data['categories']??[]).filter(row=>activeCategory(data,String(row.id)));
}
export function servicesOf(data:PreviewData,category:string):PreviewEntry[]{
  return activeCategory(data,category)?(data['services']??[]).filter(row=>row.active&&row.values['category']===category):[];
}
export function fieldsOf(data:PreviewData,category:string):DynamicField[]{
  if(!activeCategory(data,category))return [];
  return (data['fields']??[]).filter(row=>row.active&&row.values['category']===category).map(row=>({
    id:row.id,label:row.values['name'],type:row.values['type']==='عددی'?'number':row.values['type']==='انتخابی'?'select':'text',required:row.values['required']==='بله',options:splitOptions(row.values['options']??'')
  }));
}
export function validateCatalog(data:PreviewData,key:string,values:Record<string,string>,id:number|null):string|null {
  if(!['categories','services','fields','businesses'].includes(key))return null;
  if(key==='categories'){
    const parent=values['parent']??'';
    if(parent&&!activeCategory(data,parent))return 'دسته والد معتبر انتخاب کنید.';
    let cursor=parent;const seen=new Set<string>();
    while(cursor){if(cursor===String(id)||seen.has(cursor))return 'دسته‌بندی نمی‌تواند والد خودش باشد.';seen.add(cursor);cursor=(data['categories']??[]).find(x=>String(x.id)===cursor)?.values['parent']??'';}
  } else if(!activeCategory(data,values['category']??''))return 'دسته‌بندی فعال انتخاب کنید.';
  if(['categories','services','fields'].includes(key)){
    const scope=key==='categories'?'parent':'category';
    if((data[key]??[]).some(row=>row.id!==id&&row.values['name']===values['name']&&(row.values[scope]??'')===(values[scope]??'')))return 'این نام در همین دسته قبلاً تعریف شده است.';
  }
  if(key==='fields'){
    if(!['متنی','عددی','انتخابی'].includes(values['type'])||!['بله','خیر'].includes(values['required']))return 'نوع و وضعیت الزامی فیلد را مشخص کنید.';
    if(values['type']==='انتخابی'&&splitOptions(values['options']??'').length<2)return 'حداقل دو گزینه متفاوت وارد کنید.';
  }
  return null;
}
export function validateField(field:Pick<DynamicField,"type"|"required"|"options">,raw:string):{value:string;valid:boolean}{
  const value=raw.trim();
  if(!value)return {value:'',valid:!field.required};
  if(field.type==='number'){
    const normalized=normalizeDigits(value).replace('٫','.');
    return {value:normalized,valid:/^[+-]?\d+(?:\.\d+)?$/.test(normalized)&&Number.isFinite(Number(normalized))};
  }
  if(field.type==='select')return {value,valid:field.options.includes(value)};
  return {value,valid:value.length<=200};
}
