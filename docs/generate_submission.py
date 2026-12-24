"""Render DOCX, PDF, and a 15-slide PPTX from the maintained Markdown sources.

Install requirements-docs.txt in a documentation-only environment before running.
This script does not execute tests, connect to deployments, or invent result values.
"""
from pathlib import Path
import re
import shutil
from xml.sax.saxutils import escape

from docx import Document
from docx.shared import Inches, Pt, RGBColor
from pptx import Presentation
from pptx.dml.color import RGBColor as SlideColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import PP_ALIGN
from pptx.util import Inches as SlideInches, Pt as SlidePt
from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
from reportlab.lib.units import mm
from reportlab.lib.utils import ImageReader
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, ListFlowable, ListItem, Image

ROOT = Path(__file__).resolve().parent
OUT = ROOT / "exports"
REPORT = ROOT / "PROJECT_REPORT.md"
PRESENTATION = ROOT / "PRESENTATION.md"
SCREENSHOT = ROOT / "current-screenshots" / "dashboard-test.png"

DETAILS = [
    ["Xebia / MUIT Project 15", "Next.js + ASP.NET Core 10 + Python ML", "Synthetic demo data is labeled explicitly"],
    ["Compare schedules before an operating change", "Track energy together with occupied comfort", "Surface assumptions and data gaps"],
    ["Manage inventory, timetables and meter readings", "Forecast energy and model thermal response", "Review HVAC scenarios and export operating schedules"],
    ["Single-zone building and room simulations", "Managers review proposed operating changes", "Synthetic estimates require validation with measured data"],
    ["Next.js App Router dashboard", "ASP.NET Core business and identity API", "Private Python FastAPI and PostgreSQL"],
    ["Campus, building, floor, room and equipment hierarchy", "Hourly readings, timetables and notifications in PostgreSQL", "EF Core maps scenarios, recommendations and evaluations"],
    ["Identity and signed JWT with three roles", "Secure HttpOnly SameSite cookie", "Server-side proxy keeps JWT from browser JS"],
    ["Ridge models next-hour building temperature change", "The room model uses resistance and capacitance", "Occupancy, weather and installed capacity constrain room schedules"],
    ["Gradient boosting forecasts electricity demand", "ASHRAE meter/weather is a separate path", "Competition files are supplied by the owner"],
    ["Chronological train/validation/test", "MAE, RMSE and R² on the holdout", "Demo metrics use synthetic data"],
    ["Enumerate setpoints and HVAC windows", "Rank comfort violation before energy", "Occupancy-linked lighting is a candidate policy"],
    ["Playwright captures the dashboard", "Built Next.js application", "The dashboard compares baseline and optimized energy"],
    ["Next.js production build and browser flow", ".NET tests and PostgreSQL migration startup", "Python API and Docker Compose checks"],
    ["Authorize and validate real campus datasets", "Attach durable ML artifact storage", "Review any future equipment controls"],
    ["Campus energy decision support", "Validate model predictions against campus meter readings", "Questions and discussion"],
]


def blocks(markdown):
    result = []
    for raw in markdown.splitlines():
        line = raw.strip()
        if not line or line.startswith("```"):
            continue
        if line.startswith("#"):
            result.append(("heading", line.lstrip("# ")))
        elif re.match(r"^\d+\.\s+", line):
            result.append(("bullet", re.sub(r"^\d+\.\s+", "", line)))
        elif line.startswith("- "):
            result.append(("bullet", line[2:]))
        else:
            result.append(("text", line))
    return result


def clean(text):
    text = re.sub(r"\[([^\]]+)\]\([^)]*\)", r"\1", text)
    return re.sub(r"[`*_]", "", text)


def export_docx(content):
    doc = Document()
    section = doc.sections[0]
    section.top_margin = Inches(.7)
    section.bottom_margin = Inches(.7)
    normal = doc.styles["Normal"]
    normal.font.name = "Aptos"
    normal.font.size = Pt(10.5)
    normal.font.color.rgb = RGBColor(32, 52, 46)
    for kind, text in blocks(content):
        text = clean(text)
        if kind == "heading":
            level = 1 if text.startswith("WattWise:") or text in ("Project report", "Project synopsis") else 2
            p = doc.add_heading(text, level=level)
            for run in p.runs:
                run.font.color.rgb = RGBColor(25, 118, 91)
        elif kind == "bullet":
            doc.add_paragraph(text, style="List Bullet")
        else:
            doc.add_paragraph(text)
    if SCREENSHOT.is_file():
        doc.add_heading("Dashboard browser screenshot", level=2)
        doc.add_paragraph("Playwright captured the built application during the smoke test.")
        doc.add_picture(str(SCREENSHOT), width=Inches(6.2))
    doc.save(OUT / "WattWise_Project_Report.docx")


def export_pdf(content):
    styles = getSampleStyleSheet()
    styles.add(ParagraphStyle(name="WattTitle", parent=styles["Title"], textColor=colors.HexColor("#19765b"), alignment=TA_CENTER, spaceAfter=14))
    styles.add(ParagraphStyle(name="WattH2", parent=styles["Heading2"], textColor=colors.HexColor("#19765b"), spaceBefore=12, spaceAfter=5))
    styles.add(ParagraphStyle(name="WattBody", parent=styles["BodyText"], fontSize=9.5, leading=13, spaceAfter=6))
    story = []
    for kind, text in blocks(content):
        text = escape(clean(text))
        if kind == "heading":
            story.append(Paragraph(text, styles["WattTitle"] if text.startswith("WattWise:") else styles["WattH2"]))
        elif kind == "bullet":
            story.append(ListFlowable([ListItem(Paragraph(text, styles["WattBody"]))], bulletType="bullet", leftIndent=15))
            story.append(Spacer(1, 3))
        else:
            story.append(Paragraph(text, styles["WattBody"]))
    if SCREENSHOT.is_file():
        story.append(Paragraph("Dashboard browser screenshot", styles["WattH2"]))
        story.append(Image(str(SCREENSHOT), width=165*mm, height=110*mm, kind="proportional"))
    SimpleDocTemplate(str(OUT / "WattWise_Project_Report.pdf"), pagesize=A4, rightMargin=18*mm, leftMargin=18*mm, topMargin=16*mm, bottomMargin=16*mm).build(story)


def export_pptx(content):
    slides = []
    title = "WattWise | Campus Building Energy Optimizer"
    current = None
    for raw in content.splitlines():
        line = raw.strip()
        match = re.match(r"^\d+\.\s+\*\*(.*?)\*\*\s*[^\w\s]\s*(.*)$", line)
        if match:
            if current:
                slides.append(current)
            current = [clean(match.group(1)), [clean(match.group(2))]]
        elif current and line and line.startswith("- "):
            current[1].append(clean(line[2:]))
    if current:
        slides.append(current)
    prs = Presentation()
    prs.slide_width = SlideInches(13.333)
    prs.slide_height = SlideInches(7.5)
    blank = prs.slide_layouts[6]
    for index, (heading, outline) in enumerate(slides):
        bullets = DETAILS[index] if index < len(DETAILS) else [outline[0]]
        slide = prs.slides.add_slide(blank)
        background = slide.background.fill
        background.solid()
        background.fore_color.rgb = SlideColor(244, 246, 243)
        band = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, 0, 0, prs.slide_width, SlideInches(.22))
        band.fill.solid()
        band.fill.fore_color.rgb = SlideColor(25, 118, 91)
        band.line.fill.background()
        title_box = slide.shapes.add_textbox(SlideInches(.7), SlideInches(.55), SlideInches(11.9), SlideInches(1.0))
        title_frame = title_box.text_frame
        title_frame.text = title if index == 0 else heading
        title_frame.paragraphs[0].font.size = SlidePt(30 if index == 0 else 27)
        title_frame.paragraphs[0].font.bold = True
        title_frame.paragraphs[0].font.color.rgb = SlideColor(23, 47, 41)
        body_width = 6.0 if index == 11 and SCREENSHOT.is_file() else 11.6
        body = slide.shapes.add_textbox(SlideInches(.9), SlideInches(1.8), SlideInches(body_width), SlideInches(4.9)).text_frame
        body.word_wrap = True
        body.clear()
        for item in bullets[:6]:
            p = body.paragraphs[0] if len(body.paragraphs) == 1 and not body.paragraphs[0].text else body.add_paragraph()
            p.text = f"• {item}"
            p.level = 0
            p.font.size = SlidePt(20 if index == 0 else 17)
            p.font.color.rgb = SlideColor(52, 74, 64)
            p.space_after = SlidePt(13)
        if index == 11 and SCREENSHOT.is_file():
            image_width, image_height = ImageReader(str(SCREENSHOT)).getSize()
            scale = min(SlideInches(5.3) / image_width, SlideInches(4.6) / image_height)
            slide.shapes.add_picture(
                str(SCREENSHOT), SlideInches(7.3), SlideInches(1.8),
                width=round(image_width * scale), height=round(image_height * scale),
            )
        footer = slide.shapes.add_textbox(SlideInches(.7), SlideInches(7.05), SlideInches(11.9), SlideInches(.25)).text_frame.paragraphs[0]
        footer.text = f"Xebia / MUIT Project 15 · Decision-support prototype · {index + 1:02d}/{len(slides):02d}"
        footer.font.size = SlidePt(9)
        footer.font.color.rgb = SlideColor(103, 123, 113)
    prs.save(OUT / "WattWise_Project_Presentation.pptx")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    if SCREENSHOT.parent.is_dir():
        screenshot_out = OUT / "screenshots"
        for image in SCREENSHOT.parent.rglob("*.png"):
            relative = image.relative_to(SCREENSHOT.parent)
            destination = screenshot_out / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(image, destination)
    report = REPORT.read_text(encoding="utf-8")
    export_docx(report)
    export_pdf(report)
    export_pptx(PRESENTATION.read_text(encoding="utf-8"))
    print(f"Created report DOCX/PDF and presentation PPTX in {OUT}")


if __name__ == "__main__":
    main()
