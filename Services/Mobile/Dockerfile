FROM python:3.13-slim
WORKDIR /app
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1
COPY Services/Family/requirements.txt /tmp/requirements.txt
RUN pip install --no-cache-dir -r /tmp/requirements.txt && useradd --uid 10001 --create-home deprem && install -d -m 700 -o deprem -g deprem /data
COPY Services/Family/server.py Services/Family/consents.py Services/Family/consent_mail.py Services/Family/
COPY Tools/LearningApp/Online/server.py Tools/LearningApp/Online/
COPY Services/Mobile/server.py Services/Mobile/quiz.py Services/Mobile/
COPY Assets/LearningApp/Resources/LearningApp/catalog.json Assets/LearningApp/Resources/LearningApp/
COPY Docs/Magaza/web/ Docs/Magaza/web/
USER deprem
EXPOSE 8787
HEALTHCHECK --interval=30s --timeout=5s CMD python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8787/health',timeout=3)"
CMD ["python","-m","Services.Mobile.server","--database","/data/mobile.sqlite3"]
