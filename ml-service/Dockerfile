FROM python:3.12-slim
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 OMP_NUM_THREADS=1 OPENBLAS_NUM_THREADS=1
WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt && useradd --create-home --uid 10002 appuser && mkdir -p /var/lib/wattwise-model && chown appuser:appuser /var/lib/wattwise-model
COPY app ./app
USER appuser
EXPOSE 8100
HEALTHCHECK --interval=30s --timeout=5s --start-period=40s --retries=3 CMD ["python", "-c", "import os,urllib.request; urllib.request.urlopen('http://127.0.0.1:'+os.environ.get('PORT','8100')+'/health',timeout=3)"]
CMD ["sh","-c","uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8100}"]
