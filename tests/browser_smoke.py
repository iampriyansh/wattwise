"""Run against the built frontend served by uvicorn; optional playwright dependency."""
from playwright.sync_api import sync_playwright, expect
import os
from pathlib import Path
Path("e2e-screenshots").mkdir(exist_ok=True)
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=os.environ.get("CHROMIUM_PATH"),args=["--no-sandbox"])
    page=b.new_page(viewport={"width":1440,"height":1000},accept_downloads=True)
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.goto("http://127.0.0.1:8000")
    expect(page.get_by_text("Recommended controls")).to_be_visible(timeout=30000)
    expect(page.locator(".recharts-area-curve").first).to_be_visible()
    expect(page.locator(".recharts-line-curve").first).to_be_visible()
    page.screenshot(path="dashboard-test.png",full_page=True)
    page.get_by_role("button",name="Scenario lab").click()
    page.get_by_label("Peak outdoor temperature").fill("40")
    page.get_by_role("button",name="Run optimization").click()
    expect(page.get_by_role("button",name="Run optimization")).to_be_enabled(timeout=30000)
    expect(page.get_by_text("Estimated savings")).to_be_visible()
    page.screenshot(path="e2e-screenshots/scenario-lab.png",full_page=True)
    page.reload()
    page.get_by_role("button",name="Scenario lab").click()
    expect(page.get_by_label("Peak outdoor temperature")).to_have_value("40")
    page.get_by_role("button",name="Hourly report").click()
    expect(page.locator("tbody tr")).to_have_count(24)
    page.screenshot(path="e2e-screenshots/hourly-report.png",full_page=True)
    with page.expect_download() as d:
        page.get_by_role("button",name="Export CSV").click()
    assert d.value.suggested_filename=="wattwise-hourly.csv"
    page.get_by_role("button",name="Model & data").click()
    expect(page.get_by_text("Temperature MAE")).to_be_visible()
    page.screenshot(path="e2e-screenshots/model-data.png",full_page=True)
    with page.expect_download() as d:
        page.get_by_text("Download sample CSV").click()
    page.get_by_label("Thermal CSV").set_input_files(d.value.path())
    page.get_by_role("button",name="Train model",exact=True).click()
    expect(page.get_by_text("Thermal model retrained.")).to_be_visible(timeout=30000)
    page.get_by_role("button",name="Restore demo").click()
    expect(page.get_by_text("Synthetic model restored.")).to_be_visible(timeout=30000)
    page.set_viewport_size({"width":390,"height":844})
    page.get_by_role("button",name="Overview").click()
    expect(page.get_by_text("Recommended controls")).to_be_visible()
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth"),"Mobile horizontal overflow"
    page.screenshot(path="e2e-screenshots/overview-mobile.png",full_page=True)
    assert not errors,errors
    b.close()
print("Browser smoke: passed")
