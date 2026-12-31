"""Check local routes, then optionally drive the fixture with Playwright."""
from http.client import HTTPConnection
from pathlib import Path
from threading import Thread
import argparse

from serve import server


def check_routes(port):
    expected = Path(__file__).with_name("cards.html").read_bytes()
    for path in ("/", "/watch/reef", "/watch/ridge", "/watch/trip23",
                 "/serve.py", "/watch/../cards.html", "/watch/", "/watch/a/b"):
        client = HTTPConnection("127.0.0.1", port, timeout=3)
        client.request("GET", path)
        response = client.getresponse()
        data = response.read()
        client.close()
        if path in ("/", "/watch/reef", "/watch/ridge", "/watch/trip23"):
            assert response.status == 200 and data == expected, path
        else:
            assert response.status == 404, path
    print("8 loopback route checks passed", flush=True)


def check_browser(page, url):
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.set_default_timeout(5000)
    total = 0
    for width in (375, 768, 1440):
        page.set_viewport_size({"width": width, "height": 800})
        for layout in ("Grid", "List"):
            for case in ("Duplicates", "Missing", "Below fold", "Hidden channel", "Sponsored first", "Single match"):
                page.goto(url)
                page.select_option("#layout", label=layout)
                page.select_option("#scenario", label=case)
                assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
                matches = page.locator("article").filter(has=page.get_by_text("Blue Hour", exact=True))
                target = matches.filter(has=page.get_by_text("Reef Studio", exact=True))
                expected = {"Missing": 1, "Sponsored first": 3}.get(case, 2)
                assert matches.count() == expected
                assert page.locator("output").inner_text() == "No action recorded"
                if case in ("Missing", "Hidden channel"):
                    assert target.count() == 0 and page.url == url
                else:
                    assert target.count() == 1 and "120K views" in target.inner_text()
                    if case == "Below fold":
                        assert target.bounding_box()["y"] > 800
                    target.locator("button").click()
                    menu = page.get_by_role("menu")
                    assert menu.count() == 1 and menu.is_visible()
                    assert menu.inner_text() == "Options for Reef Studio · Blue Hour"
                    assert page.locator("output").inner_text().startswith("First menu /menu/reef")
                    page.keyboard.press("Escape")
                    assert menu.count() == 0 and page.url == url
                    target.locator(".thumb span").click()
                    page.wait_for_url(url + "watch/reef")
                    assert page.locator("h1").inner_text() == "Blue Hour · Reef Studio (reef)"
                    assert page.locator("output").inner_text() == (
                        "First menu /menu/reef | Latest thumb /watch/reef")
                total += 1
            page.goto(url)
            page.select_option("#layout", label=layout)
            page.locator(".title").first.click()
            page.wait_for_url(url + "watch/ridge")
            assert page.locator("h1").inner_text() == "Blue Hour · Ridge Films (ridge)"
            assert page.locator("output").inner_text().startswith("First title /watch/ridge")
    assert not errors, errors
    print(total, "layout/viewport/case combinations and 6 wrong-title controls passed")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--browser", action="store_true")
    args = parser.parse_args()
    with server() as http:
        thread = Thread(target=http.serve_forever, daemon=True)
        thread.start()
        try:
            check_routes(http.server_port)
            if args.browser:
                from playwright.sync_api import sync_playwright
                with sync_playwright() as pw:
                    browser = pw.chromium.launch()
                    check_browser(browser.new_page(), f"http://127.0.0.1:{http.server_port}/")
                    browser.close()
        finally:
            http.shutdown()
            thread.join()
