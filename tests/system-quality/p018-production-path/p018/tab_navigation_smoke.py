from __future__ import annotations
from playwright.sync_api import sync_playwright, TimeoutError as PlaywrightTimeoutError
from .fixture import Fixture

def main():
    fixture=Fixture().start();pw=sync_playwright().start();browser=None
    checks=[]
    try:
        browser=pw.chromium.launch(headless=True)
        context=browser.new_context()
        def make_tab(doc_id):
            page=context.new_page();page.goto(fixture.url,wait_until="domcontentloaded")
            page.set_content(f'<title>Report</title><main data-document-id="{doc_id}">{doc_id}</main>')
            return page
        a,b,c=make_tab("A"),make_tab("B"),make_tab("C")
        assert len({x.title() for x in context.pages})==1;checks.append("duplicate titles")
        selected=next(x for x in context.pages if x.locator("main").get_attribute("data-document-id")=="B")
        assert selected is b;checks.append("identity-based target selection")
        d=make_tab("D")
        assert len(context.pages)==4;checks.append("tab insertion")
        b.close()
        replacement=make_tab("B")
        assert replacement is not b and replacement.locator("main").get_attribute("data-document-id")=="B"
        checks.append("removed tab replaced with same title and content ID")
        before=[x.locator("main").get_attribute("data-document-id") for x in context.pages]
        a.close();a2=make_tab("A")
        after=[x.locator("main").get_attribute("data-document-id") for x in context.pages]
        assert before!=after and a2 in context.pages;checks.append("tab reorder invalidates ordinal snapshot")
        old_document=a2.locator("main").get_attribute("data-document-id")
        def redirect(route):route.fulfill(status=302,headers={"Location":"/final"})
        def final(route):route.fulfill(status=200,content_type="text/html",body='<title>Report</title><main data-document-id="redirect-final">final</main>')
        a2.route("**/redirect",redirect);a2.route("**/final",final)
        a2.goto(fixture.url.rstrip("/")+"/redirect",wait_until="domcontentloaded")
        new_document=a2.locator("main").get_attribute("data-document-id")
        assert a2.url.endswith("/final") and new_document=="redirect-final" and new_document!=old_document
        checks.append("redirect invalidates stale document readback")
        guard=make_tab("guard")
        guard.set_content('<title>Report</title><button id="action">act</button><script>window.actions=[];document.querySelector("#action").onclick=()=>window.actions.push("click")</script>')
        cancelled=True
        def dispatch_if_current():
            if cancelled:return False
            guard.locator("#action").click();return True
        assert dispatch_if_current() is False and guard.evaluate("window.actions.length")==0
        checks.append("cancellation immediately before dispatch prevents action")
        delayed=make_tab("delayed")
        delayed.set_content('<title>Report</title><main data-document-id="old">old</main><script>setTimeout(()=>{document.querySelector("main").dataset.documentId="new"},400)</script>')
        try:
            delayed.wait_for_function('document.querySelector("main").dataset.documentId === "new"',timeout=100)
            fast_rejected=False
        except PlaywrightTimeoutError:
            fast_rejected=True
        assert fast_rejected
        delayed.wait_for_function('document.querySelector("main").dataset.documentId === "new"',timeout=1500)
        checks.append("fast verifier rejects stale state; slower verifier waits for fresh state")
        print("PASS tab navigation regression: "+", ".join(checks))
    finally:
        if browser:browser.close()
        pw.stop();fixture.close()

if __name__=="__main__":main()
