"""Actual default 12-item discovery pages from the expanded local database."""
import argparse,re,urllib.parse
from pathlib import Path
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
parser.add_argument('--output',required=False)
args=parser.parse_args()
base=args.base.rstrip('/')
assert urllib.parse.urlsplit(base).scheme=='https' and urllib.parse.urlsplit(base).hostname in ('localhost','127.0.0.1')
expect.set_options(timeout=30000)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    page=ctx.new_page()
    received=[]
    def record(response):
        if '/api/v1/workspace/customer/explore?' in response.url and response.status==200:
            received.append(urllib.parse.parse_qs(urllib.parse.urlsplit(response.url).query))
    page.on('response',record)
    page.goto(base+'/#/customer/login')
    page.get_by_role('textbox',name='شماره موبایل').fill('09000004001')
    with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
        page.get_by_role('button',name='دریافت کد ورود').click()
    fixture_code=otp_response.value.json()["testCode"]
    expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
    page.get_by_role('button',name='تأیید',exact=True).click()
    expect(page).to_have_url(base+'/#/customer/home')
    recent=page.get_by_role('region',name='نوبت‌های هفت روز اخیر')
    expect(recent).to_be_visible()
    expect(recent.get_by_role('link',name='همه نوبت‌ها')).to_have_attribute('href',re.compile(r'#/customer/appointments$'))
    # Real SQLite response; those exact records (or explicit empty state) must render.
    result=page.evaluate("""async()=>await (await fetch('/api/v1/workspace/customer/bookings/recent',{headers:{'X-PerTime-Panel':'customer'},cache:'no-store'})).json()""")
    if result['items']:
        expect(recent.locator('.recent-row')).to_have_count(len(result['items']))
        expect(recent.locator('.recent-row').first).to_contain_text(result['items'][0]['businessName'])
    else:
        expect(recent.get_by_text('در این هفت روز نوبتی ثبت نشده است.')).to_be_visible()

    page.goto(base+'/#/customer/businesses')
    cards=page.locator('.directory-card-wrap')
    expect(cards).to_have_count(12)
    expect(cards.first).to_have_attribute('data-member','true')
    assert received and received[0].get('size')==['12'] and 'afterId' not in received[0]
    # No test route interception or size change: use the real 12-row default,
    # and trigger normal IntersectionObserver by scrolling the page.
    sentinel=page.locator('.explore-more')
    for _ in range(10):
        if not sentinel.count():break
        before=cards.count()
        sentinel.scroll_into_view_if_needed()
        page.wait_for_function('(before)=>document.querySelectorAll(".directory-card-wrap").length>before',arg=before)
        expect(page.locator('.explore-skeleton')).to_have_count(0)
    expect(page.get_by_text('پایان فهرست',exact=False)).to_be_visible()
    ids=cards.evaluate_all('(cards)=>cards.map(c=>c.dataset.businessId)')
    memberships=cards.evaluate_all('(cards)=>cards.map(c=>c.dataset.member)')
    assert len(ids)>=20 and len(ids)==len(set(ids))
    assert memberships==sorted(memberships,reverse=True)
    assert len(received)>=2 and all(r.get('size')==['12'] and 'afterId' in r and 'afterMember' in r for r in received[1:])
    if args.output:
        Path(args.output).parent.mkdir(parents=True,exist_ok=True)
        page.evaluate('window.scrollTo(0,0)')
        page.screenshot(path=args.output,full_page=True)
    browser.close()
print('Expanded SQLite mobile browser: actual default 12-item cursor, infinite scroll, member-first ordering and all registered rows passed.')
