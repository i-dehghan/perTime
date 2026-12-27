"""Actual mobile provider category/service/optional-visit-field workflow, isolated SQLite only."""
import argparse,re,uuid,base64
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
args=parser.parse_args()
assert urlparse(args.base).scheme=='https' and urlparse(args.base).hostname in ('127.0.0.1','localhost')
expect.set_options(timeout=30000)
suffix=uuid.uuid4().hex[:6]
service='پیرایش داماد '+suffix
renamed=service+' ویرایش'
other_service='اصلاح مو '+suffix
field='مدل کوتاهی '+suffix
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,viewport={'width':390,'height':844},locale='fa-IR',timezone_id='Asia/Tehran')
    tile_requests=[]
    mock_tile=base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGO48/oxEDFAKABKigqpPAut8AAAAABJRU5ErkJggg==')
    def tile(route):
        tile_requests.append(route.request.url)
        route.fulfill(status=200,content_type='image/png',body=mock_tile)
    ctx.route('https://tile.openstreetmap.org/**',tile)
    unexpected_map=[]
    def refuse_optional_map(route):
        unexpected_map.append(route.request.url)
        route.abort()
    ctx.route('**/maps/local-config.json',refuse_optional_map)
    ctx.route('**/maps/vendor/**',refuse_optional_map)
    page=ctx.new_page()
    errors=[]
    page.on('pageerror',lambda e: errors.append(type(e).__name__))
    def enter(role,mobile):
        page.goto(args.base+f'/#/{role}/login')
        page.get_by_role('textbox',name='شماره موبایل').fill(mobile)
        with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
            page.get_by_role('button',name='دریافت کد ورود').click()
        fixture_code=otp_response.value.json()["testCode"]
        expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(args.base+f'/#/{role}/home')
    def api(path,role='provider',data=None,status=200):
        result=page.evaluate("""async ({path,role,data})=>{
          const response=await fetch('/api/v1'+path,{method:data===null?'GET':'POST',headers:{'X-PerTime-Panel':role,'X-PerTime-Identity':'1','X-PerTime-Workspace':'1','Content-Type':'application/json'},cache:'no-store',credentials:'same-origin',body:data===null?undefined:JSON.stringify(data)});
          const value=await response.text();return {status:response.status,body:value?JSON.parse(value):null};
        }""",{'path':path,'role':role,'data':data})
        assert result['status']==status,(path,result['status'],status)
        return result['body']
    def geometry(selector):
        card=page.locator(selector)
        expect(card).to_be_visible()
        assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2'), page.evaluate("""()=>[...document.querySelectorAll('body *')].filter(e=>{const r=e.getBoundingClientRect();return r.width>0&&(r.left<-2||r.right>innerWidth+2||e.scrollWidth>e.clientWidth+2)}).map(e=>({tag:e.tagName,cls:e.className?.baseVal??e.className,left:Math.round(e.getBoundingClientRect().left),right:Math.round(e.getBoundingClientRect().right),scroll:e.scrollWidth,client:e.clientWidth})).slice(0,30)""")
        assert card.evaluate('(el)=>el.scrollWidth <= el.clientWidth+2')
        bounds=card.bounding_box()
        assert bounds and bounds['width']<=390 and bounds['x']>=-2 and bounds['x']+bounds['width']<=392
    enter('provider','09000001949')
    business_name='Synthetic UI '+suffix
    page.goto(args.base+'/#/provider/setup')
    expect(page.get_by_label('نام کسب‌وکار',exact=True)).to_be_visible()
    page.get_by_label('کسب‌وکار',exact=True).select_option('')
    for label,value in [('نام','آرش'),('نام خانوادگی','آزمایشی'),('نام کسب‌وکار',business_name),('استان محل کار','تهران'),('شهر محل کار','تهران'),('آدرس محل کار','نشانی آزمایشی')]:
        page.get_by_label(label,exact=True).fill(value)
    map_widget=page.locator('pertime-iran-map')
    map_widget.get_by_label('عرض جغرافیایی',exact=True).fill('۳۵٫۶۸۹۲')
    map_widget.get_by_label('طول جغرافیایی',exact=True).fill('۵۱٫۳۸۹')
    map_widget.get_by_role('button',name='ثبت مختصات دستی').click()
    expect(map_widget.get_by_label('عرض جغرافیایی',exact=True)).to_have_value('35.689200')
    assert not tile_requests
    page.get_by_role('button',name='ذخیره اطلاعات').click()
    expect(page.get_by_text('مشخصات کسب‌وکار در سرور ذخیره شد.',exact=True)).to_be_visible()
    bid=next(r['id'] for r in api('/workspace/businesses') if r['name']==business_name)
    path=f'/workspace/businesses/{bid}'
    profile=api(path+'/profile')
    assert (profile['latitude'],profile['longitude'])==(35.6892,51.389)
    page.goto(args.base+f'/#/provider/category?businessId={bid}')
    geometry('.provider-category-picker')
    page.get_by_role('button',name='آرایشگاه',exact=True).click()
    save=page.get_by_role('button',name='ذخیره دسته‌بندی')
    expect(save).to_be_enabled()
    save.click()
    expect(page.get_by_text('دسته‌بندی کسب‌وکار ذخیره شد.',exact=True)).to_be_visible()
    expect(page.locator('.category-current')).to_contain_text('آرایشگاه')
    page.get_by_role('link',name='مدیریت خدمات',exact=True).click()
    geometry('.provider-service-editor')
    page.get_by_label('نام خدمت',exact=True).fill(service)
    page.get_by_label('تناوب (روز)',exact=True).fill('30')
    page.get_by_role('button',name='ثبت خدمت',exact=True).click()
    offered=page.locator('article.service-management').filter(has_text=service)
    expect(offered).to_be_visible()
    offered.get_by_role('button',name='ویرایش خدمت').click()
    page.get_by_label('نام خدمت',exact=True).fill(renamed)
    page.get_by_label('تناوب (روز)',exact=True).fill('60')
    page.get_by_role('button',name='ذخیره ویرایش').click()
    offered=page.locator('article.service-management').filter(has_text=renamed)
    expect(offered).to_be_visible()
    expect(offered).to_contain_text('۶۰')
    offered.get_by_role('button',name='فیلدهای اختصاصی',exact=True).click()
    panel=page.locator('.service-fields')
    geometry('.provider-service-editor')
    panel.get_by_label('عنوان فیلد').fill(field)
    panel.get_by_label('نوع فیلد').select_option(label='انتخابی')
    panel.get_by_label('گزینه‌های فیلد').fill('کلاسیک، مدرن')
    panel.get_by_role('button',name='افزودن فیلد اختیاری').click()
    f=panel.locator('article.service-management').filter(has_text=field)
    expect(f).to_contain_text('اختیاری')
    expect(f).to_contain_text('کلاسیک')
    f.get_by_role('button',name='غیرفعال‌سازی فیلد').click()
    expect(f.get_by_role('button',name='فعال‌سازی فیلد',exact=True)).to_be_visible()
    f.get_by_role('button',name='فعال‌سازی فیلد',exact=True).click()
    expect(f.get_by_role('button',name='غیرفعال‌سازی فیلد')).to_be_visible()
    panel.get_by_role('button',name='بستن').click()
    page.get_by_label('نام خدمت',exact=True).fill(other_service)
    page.get_by_label('تناوب (روز)',exact=True).fill('30')
    page.get_by_role('button',name='ثبت خدمت',exact=True).click()
    expect(page.locator('article.service-management').filter(has_text=other_service)).to_be_visible()
    api(path+'/relationships',data={'mobile':'09000001950'},status=204)
    enter('customer','09000001950')
    assert not any(b['id']==bid for b in api('/workspace/customer/businesses','customer')['businesses'])
    rel=next(r for r in api('/workspace/customer/relationships','customer') if r['businessId']==str(bid))
    api('/workspace/customer/relationships/'+rel['relationshipId']+'/decision','customer',{'state':'granted'},204)
    member=next(b for b in api('/workspace/customer/businesses','customer')['businesses'] if b['id']==bid)
    assert (member['latitude'],member['longitude'])==(35.6892,51.389)
    page.goto(args.base+f'/#/customer/details?business={bid}')
    map_widget=page.locator('pertime-iran-map')
    expect(map_widget).to_be_visible()
    assert not tile_requests and not unexpected_map
    map_widget.get_by_role('button',name='نمایش نقشه ایران').click()
    expect(map_widget.locator('.osm-surface')).to_be_visible()
    expect(map_widget.locator('.map-attribution a')).to_have_text('© OpenStreetMap contributors')
    expect(map_widget.locator('.map-pin')).to_be_visible()
    page.wait_for_function("document.querySelector('.map-tile')?.naturalWidth > 0")
    assert tile_requests and not unexpected_map
    geometry('.iran-map')
    expect(map_widget.get_by_role('link',name='باز کردن موقعیت در OpenStreetMap')).to_have_attribute('href',re.compile(r'mlat=35\.689200&mlon=51\.389000'))
    map_widget.get_by_role('button',name='بستن نقشه').click()
    expect(map_widget.locator('.map-tile')).to_have_count(0)
    page.goto(args.base+f'/#/provider/visit?businessId={bid}')
    page.get_by_label('انتخاب مشتری').select_option(index=1)
    service_select=page.get_by_label('نوع خدمت',exact=True)
    service_select.select_option(label=other_service)
    expect(page.get_by_label(field)).to_have_count(0)
    service_select.select_option(label=renamed)
    value=page.get_by_label(field)
    expect(value).to_be_visible()
    value.select_option(label='کلاسیک')
    page.get_by_role('button',name='ذخیره مراجعه').click()
    expect(page.get_by_text('مراجعه ذخیره شد.')).to_be_visible()
    visit=api(path+'/customer-visits')[0]
    assert visit['service']==renamed and any(f['label']==field and f['value']=='کلاسیک' and f['required'] is False for f in visit['customFields'])
    page.goto(args.base+f'/#/provider/category?businessId={bid}')
    page.get_by_role('button',name='دندانپزشکی',exact=True).click()
    save=page.get_by_role('button',name='ذخیره دسته‌بندی')
    expect(save).to_be_disabled()
    conflict=page.locator('.category-conflict')
    expect(conflict.locator('article')).to_have_count(2)
    geometry('.provider-category-picker')
    conflict.locator('article').filter(has_text=renamed).get_by_role('button',name='غیرفعال‌سازی').click()
    expect(conflict.locator('article')).to_have_count(1)
    expect(save).to_be_disabled()
    conflict.locator('article').filter(has_text=other_service).get_by_role('button',name='غیرفعال‌سازی').click()
    expect(save).to_be_enabled()
    save.click()
    expect(page.locator('.category-current')).to_contain_text('دندانپزشکی')
    assert api(path+'/customer-visits')[0]['customFields']==visit['customFields']
    assert not errors,errors
    browser.close()
print('SQLite mobile browser: selected/saved category, explicit conflict actions, service edit, optional field editor and actual visit form with scoped persisted fields passed.')
