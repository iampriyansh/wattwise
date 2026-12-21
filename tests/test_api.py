import os,tempfile,unittest,base64,io
from pathlib import Path
from datetime import datetime,timedelta
import csv
temp=tempfile.TemporaryDirectory()
os.environ["WATTWISE_DB"]=str(Path(temp.name)/"test.sqlite3")
os.environ.pop("DATABASE_URL",None)
from fastapi.testclient import TestClient
from backend.main import app
from backend import storage
client=TestClient(app)

class ApiTests(unittest.TestCase):
    def test_health(self):
        response=client.get("/api/health")
        self.assertEqual(response.json(),{"status":"ok","database":"sqlite","database_ready":True})
        self.assertEqual(response.headers["x-content-type-options"],"nosniff")
        self.assertEqual(response.headers["x-frame-options"],"DENY")
    def test_metrics(self):
        m=client.get("/api/model").json()["metrics"]
        self.assertEqual(m["rows"],2160)
        self.assertEqual(m["train_rows"]+m["validation_rows"]+m["test_rows"],m["rows"])
        self.assertEqual(m["fit_rows"],m["train_rows"]+m["validation_rows"])
        self.assertLess(m["thermal_mae"],.2)
        self.assertLess(m["energy_mae"],m["energy_baseline_mae"])
        for key in ("thermal_rmse","thermal_r2","energy_rmse","energy_r2","energy_baseline_rmse","energy_baseline_r2"):
            self.assertIn(key,m)
        self.assertGreaterEqual(m["thermal_rmse"],m["thermal_mae"])
        self.assertGreaterEqual(m["energy_rmse"],m["energy_mae"])
        self.assertEqual(set(m["energy_feature_importance"]),{"hour_sin","hour_cos","outdoor_temperature_c","occupants"})
    def test_optimization(self):
        r=client.post("/api/simulate",json={}).json()
        self.assertEqual(len(r["optimized"]["hours"]),24)
        self.assertTrue(r["comfort_feasible"])
        self.assertGreater(r["savings_kwh"],0)
        self.assertAlmostEqual(r["savings_kwh"],r["baseline"]["energy"]-r["optimized"]["energy"])
        self.assertEqual(client.get("/api/last-run").json()["result"],r)
        self.assertAlmostEqual(r["cost_savings"],r["savings_kwh"]*8)
        self.assertEqual(r["optimized"]["violation_hours"],0)
    def test_infeasible(self):
        r=client.post("/api/simulate",json={"capacity":0,"peak":45}).json()
        self.assertFalse(r["comfort_feasible"])
    def test_validation(self):
        for obj in ({"close_hour":5},{"peak":999},{"min_comfort":29,"max_comfort":25}):
            self.assertEqual(client.post("/api/simulate",json=obj).status_code,422)
        self.assertEqual(client.post("/api/train",content=b"bad").status_code,422)
    def test_train_reset(self):
        sample=client.get("/api/sample.csv")
        self.assertEqual(sample.status_code,200)
        try:
            self.assertEqual(client.post("/api/train",content=sample.content).status_code,200)
            self.assertEqual(storage.get("thermal")["source"],"User-supplied thermal CSV")
        finally: self.assertEqual(client.post("/api/reset").status_code,200)
    def test_ashrae(self):
        a,b,m=io.StringIO(),io.StringIO(),io.StringIO()
        x,y,z=csv.writer(a),csv.writer(b),csv.writer(m)
        x.writerow(["building_id","meter","timestamp","meter_reading"])
        y.writerow(["site_id","timestamp","air_temperature"])
        z.writerow(["building_id","site_id"])
        z.writerow([3,2])
        for i in range(240):
            t=datetime(2016,1,1)+timedelta(hours=i)
            x.writerow([3,0,t,10+(i%24)])
            y.writerow([2,t,22+(i%24)/2])
        payload={"train_b64":base64.b64encode(a.getvalue().encode()).decode(),"weather_b64":base64.b64encode(b.getvalue().encode()).decode(),"metadata_b64":base64.b64encode(m.getvalue().encode()).decode(),"building_id":3,"site_id":None}
        r=client.post("/api/ashrae",json=payload)
        self.assertEqual(r.status_code,200,r.text)
        self.assertEqual(r.json()["rows"],240)
        self.assertEqual(r.json()["train_rows"]+r.json()["validation_rows"]+r.json()["test_rows"],240)
        self.assertIn("rmse",r.json())
        self.assertIn("r2",r.json())
        self.assertEqual(set(r.json()["feature_importance"]),{"hour_sin","hour_cos","weekday","air_temperature_c"})
        self.assertEqual(len(r.json()["recent"]),24)
        self.assertEqual(client.get("/api/model").json()["ashrae"]["building_id"],3)
        payload["site_id"]=90
        self.assertEqual(client.post("/api/ashrae",json=payload).status_code,422)

if __name__=="__main__": unittest.main()
