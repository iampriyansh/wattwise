"""Deterministic single-zone hourly energy twin and chronological forecasting."""
import csv
import io
import math
import numpy as np
from sklearn.linear_model import Ridge
from sklearn.ensemble import HistGradientBoostingRegressor
from sklearn.inspection import permutation_importance

HEADER = ["hour", "outdoor_c", "occupants", "indoor_c", "hvac_kwh", "lighting_kwh", "total_kwh", "next_indoor_c"]
def sun(h): return max(0., math.sin((h-6)*math.pi/12))
def outdoor(h, peak): return peak-5+5*math.cos((h-15)*math.pi/12)
def demo():
    rng=np.random.default_rng(15)
    t=26.
    rows=[]
    for d in range(90):
        peak=rng.uniform(29,43)
        target=rng.uniform(22,27)
        for h in range(24):
            o=outdoor(h,peak)+rng.normal(0,.25)
            n=int(rng.integers(20,161)) if 8<=h<18 and d%7!=6 else 0
            free=t+.105*(o-t)+.004*n+.48*sun(h)
            ac=float(np.clip((free-target)/.083,0,55)) if 7<=h<19 else 0.
            nxt=free-.083*ac+rng.normal(0,.12)
            light=5.5 if 7<=h<20 else .6
            total=ac+light+4+.025*n+sun(h)*1.8+rng.uniform(0,.5)
            rows.append([h,o,n,t,ac,light,total,nxt])
            t=nxt
    return np.array(rows,dtype=float)

def csv_rows(raw):
    reader=csv.DictReader(io.StringIO(raw.decode("utf-8-sig")))
    if reader.fieldnames!=HEADER: raise ValueError("CSV header must match the downloadable thermal data template.")
    rows=[]
    for i,r in enumerate(reader,2):
        if i>50002: raise ValueError("Maximum 50,000 readings.")
        try: row=[float(r[c]) for c in HEADER]
        except (ValueError,TypeError,KeyError): raise ValueError(f"Invalid numeric value on line {i}.")
        h,o,n,t,a,l,e,y=row
        if not all(map(math.isfinite,row)) or not (0<=h<=23 and h==int(h) and -50<=o<=65 and 0<=n<=5000 and 0<=t<=60 and a>=0 and l>=0 and a+l<=e<=10000 and 0<=y<=60):
            raise ValueError(f"Invalid reading on line {i}.")
        if rows and h!=(rows[-1][0]+1)%24: raise ValueError(f"Hourly sequence is discontinuous on line {i}.")
        rows.append(row)
    if len(rows)<120: raise ValueError("At least 120 consecutive hourly records are required.")
    return np.array(rows)

def features(r): return [r[1]-r[3],r[2],sun(r[0]),r[4]]
def baseload(r): return [r[2],sun(r[0])]
def forecast_features(r): return [math.sin(r[0]*math.pi/12),math.cos(r[0]*math.pi/12),r[1],r[2]]
def mae(a,b): return float(np.mean(np.abs(np.asarray(a)-np.asarray(b))))
def rmse(a,b): return float(np.sqrt(np.mean((np.asarray(a)-np.asarray(b))**2)))
def r2(a,b):
    actual=np.asarray(a,dtype=float); predicted=np.asarray(b,dtype=float)
    denominator=float(np.sum((actual-actual.mean())**2))
    return float(1-np.sum((actual-predicted)**2)/denominator) if denominator>0 else 0.0

class Twin:
    def __init__(self, rows, source):
        self.rows=rows
        self.source=source
        train_end=int(len(rows)*.6)
        validation_end=int(len(rows)*.8)
        tr,va,te=rows[:train_end],rows[train_end:validation_end],rows[validation_end:]
        fit=rows[:validation_end]
        x_train=np.array([features(r) for r in tr]); x_validation=np.array([features(r) for r in va])
        thermal_target=tr[:,7]-tr[:,3]
        validation_thermal_target=va[:,7]-va[:,3]
        thermal_choices=[]
        for alpha in (.001,.01,.1,1.0):
            candidate=Ridge(alpha=alpha).fit(x_train,thermal_target)
            score=mae(validation_thermal_target,candidate.predict(x_validation))
            thermal_choices.append((score,alpha))
        thermal_alpha=min(thermal_choices)[1]
        self.thermal=Ridge(alpha=thermal_alpha).fit(np.array([features(r) for r in fit]),fit[:,7]-fit[:,3])
        w=self.thermal.coef_
        if w[3]>=-.0001 or not 0<=w[0]<=1: raise ValueError("Cooling response is not identifiable or stable. Supply varied measured temperatures and HVAC loads.")
        x_base_train=np.array([baseload(r) for r in tr]); x_base_validation=np.array([baseload(r) for r in va])
        base_target=tr[:,6]-tr[:,4]-tr[:,5]
        base_validation_target=va[:,6]-va[:,4]-va[:,5]
        base_choices=[]
        for alpha in (.001,.01,.1,1.0):
            candidate=Ridge(alpha=alpha).fit(x_base_train,base_target)
            base_choices.append((mae(base_validation_target,candidate.predict(x_base_validation)),alpha))
        base_alpha=min(base_choices)[1]
        self.base=Ridge(alpha=base_alpha).fit(np.array([baseload(r) for r in fit]),fit[:,6]-fit[:,4]-fit[:,5])
        x_energy_train=np.array([forecast_features(r) for r in tr]); x_energy_validation=np.array([forecast_features(r) for r in va])
        energy_choices=[]
        for iterations in (50,100,150):
            candidate=HistGradientBoostingRegressor(max_iter=iterations,random_state=15).fit(x_energy_train,tr[:,6])
            energy_choices.append((mae(va[:,6],candidate.predict(x_energy_validation)),iterations,candidate))
        _,energy_iterations,validation_model=min(energy_choices,key=lambda item:item[0])
        importance=permutation_importance(validation_model,x_energy_validation,va[:,6],n_repeats=3,random_state=15,scoring="neg_mean_absolute_error")
        self.forecaster=HistGradientBoostingRegressor(max_iter=energy_iterations,random_state=15).fit(np.array([forecast_features(r) for r in fit]),fit[:,6])
        pred=self.forecaster.predict(np.array([forecast_features(r) for r in te]))
        thermal_pred=te[:,3]+self.thermal.predict(np.array([features(r) for r in te]))
        baseline=np.full(len(te),fit[:,6].mean())
        self.metrics={"source":source,"rows":len(rows),"train_rows":len(tr),"validation_rows":len(va),"fit_rows":len(fit),"test_rows":len(te),
          "thermal_mae":mae(te[:,7],thermal_pred),"thermal_rmse":rmse(te[:,7],thermal_pred),"thermal_r2":r2(te[:,7],thermal_pred),
          "energy_mae":mae(te[:,6],pred),"energy_rmse":rmse(te[:,6],pred),"energy_r2":r2(te[:,6],pred),
          "energy_baseline_mae":mae(te[:,6],baseline),"energy_baseline_rmse":rmse(te[:,6],baseline),"energy_baseline_r2":r2(te[:,6],baseline),
          "selected_thermal_alpha":float(thermal_alpha),"selected_base_alpha":float(base_alpha),"selected_energy_iterations":int(energy_iterations),
          "energy_feature_importance":dict(zip(["hour_sin","hour_cos","outdoor_temperature_c","occupants"],map(float,importance.importances_mean))),
          "coefficients":dict(zip(["outdoor_exchange","occupant_gain","solar_gain","cooling_response"],map(float,w))),
          "validation":"Chronological 60/20/20 train/validation/test split; validation selects Ridge alpha and boosting iterations; final test remains untouched.",
          "light_kw":float(np.percentile(fit[:,5],95))}
        self.recent=[{"hour":i,"actual":float(r[6]),"predicted":float(p)} for i,(r,p) in enumerate(zip(te[-24:],pred[-24:]))]
    def simulation(self,c):
        h=np.arange(24)
        o=np.array([outdoor(i,c.peak) for i in h])
        n=np.where((h>=c.open_hour)&(h<c.close_hour),c.occupants,0)
        s=np.array([sun(i) for i in h])
        base=np.maximum(0,self.base.predict(np.column_stack([n,s])))
        forecasts=np.maximum(0,self.forecaster.predict(np.array([forecast_features([i,o[i],n[i]]) for i in h])))
        w=self.thermal.coef_; intercept=float(self.thermal.intercept_)
        light=self.metrics["light_kw"]
        def run(target,start,end,smart):
            t=c.initial; hours=[]
            for i in h:
                free=t+intercept+w[0]*(o[i]-t)+w[1]*n[i]+w[2]*s[i]
                cooling=float(np.clip((free-target)/-w[3],0,c.capacity)) if start<=i<end else 0.
                nxt=free+w[3]*cooling
                lighting=light if (n[i]>0 if smart else start<=i<end) else min(light,.6)
                load=float(base[i]+cooling+lighting)
                violation=max(0.,c.min_comfort-min(t,nxt),max(t,nxt)-c.max_comfort) if n[i]>0 else 0.
                hours.append({"hour":int(i),"outdoor":float(o[i]),"occupants":int(n[i]),"indoor":float(t),"next_indoor":float(nxt),"hvac":cooling,"lighting":float(lighting),"energy":load,"violation":float(violation),"forecast":float(forecasts[i])})
                t=nxt
            return {"target":float(target),"start":int(start),"end":int(end),"smart_lighting":smart,"energy":sum(r["energy"] for r in hours),"hvac":sum(r["hvac"] for r in hours),"lighting":sum(r["lighting"] for r in hours),"violation_hours":sum(r["violation"]>.01 for r in hours),"degree_hours":sum(r["violation"] for r in hours),"hours":hours}
        current=run(c.target,c.hvac_start,c.hvac_end,False)
        best=current; count=1
        def rank(x): return (x["violation_hours"],round(x["degree_hours"],3),round(x["energy"],6),x["end"]-x["start"])
        for target in np.arange(c.min_comfort,c.max_comfort+.00001,.5):
            for start in range(c.open_hour+1):
                for end in range(c.open_hour+1,c.close_hour+1):
                    candidate=run(target,start,end,True); count+=1
                    if rank(candidate)<rank(best): best=candidate
        savings=current["energy"]-best["energy"]
        return {"baseline":current,"optimized":best,"savings_kwh":savings,"savings_pct":100*savings/current["energy"] if current["energy"] else 0,"cost_savings":savings*c.tariff,"carbon_savings":savings*c.carbon_factor,"candidates":count,"comfort_feasible":best["violation_hours"]==0,"source":self.source,"assumptions":"Single-zone simulation, hourly synthetic weather profile; estimated savings, no real equipment control."}

def ashrae(train_bytes,weather_bytes,building_id,site_id,metadata_bytes=None):
    """Electricity meter (meter 0), one building and its matching weather site."""
    import pandas as pd
    if metadata_bytes:
        metadata=pd.read_csv(io.BytesIO(metadata_bytes),usecols=["building_id","site_id"])
        selected=metadata.loc[metadata.building_id==building_id,"site_id"].dropna().unique()
        if len(selected)!=1: raise ValueError("Building metadata must contain exactly one site for the selected building.")
        metadata_site=int(selected[0])
        if site_id is not None and int(site_id)!=metadata_site: raise ValueError("Entered site ID does not match building metadata.")
        site_id=metadata_site
    if site_id is None: raise ValueError("Provide building_metadata.csv or a matching weather site ID.")
    d=pd.read_csv(io.BytesIO(train_bytes),usecols=["building_id","meter","timestamp","meter_reading"])
    w=pd.read_csv(io.BytesIO(weather_bytes),usecols=["site_id","timestamp","air_temperature"])
    d=d[(d.building_id==building_id)&(d.meter==0)]
    w=w[w.site_id==site_id]
    d=d.merge(w,on="timestamp",how="inner",validate="many_to_one").dropna().sort_values("timestamp")
    d=d.drop_duplicates("timestamp")
    d=d[(d.meter_reading>=0)&np.isfinite(d.meter_reading)&np.isfinite(d.air_temperature)]
    if len(d)<120: raise ValueError("Need at least 120 matched electricity and weather records.")
    ts=pd.to_datetime(d.timestamp,errors="raise")
    h=ts.dt.hour.to_numpy(); day=ts.dt.dayofweek.to_numpy()
    x=np.column_stack([np.sin(h*np.pi/12),np.cos(h*np.pi/12),day,d.air_temperature.to_numpy()])
    y=d.meter_reading.to_numpy()
    train_end=int(len(y)*.6); validation_end=int(len(y)*.8)
    choices=[]
    for iterations in (50,100,150):
        candidate=HistGradientBoostingRegressor(random_state=15,max_iter=iterations).fit(x[:train_end],y[:train_end])
        choices.append((mae(y[train_end:validation_end],candidate.predict(x[train_end:validation_end])),iterations,candidate))
    _,selected_iterations,validation_model=min(choices,key=lambda item:item[0])
    importance=permutation_importance(validation_model,x[train_end:validation_end],y[train_end:validation_end],n_repeats=3,random_state=15,scoring="neg_mean_absolute_error")
    model=HistGradientBoostingRegressor(random_state=15,max_iter=selected_iterations).fit(x[:validation_end],y[:validation_end])
    p=np.maximum(0,model.predict(x[validation_end:]))
    baseline=np.full(len(p),y[:validation_end].mean())
    recent_actual=y[validation_end:][-24:]; recent_pred=p[-24:]
    return {"source":"ASHRAE electricity meter and weather (user supplied)","building_id":building_id,"site_id":site_id,"rows":len(y),"train_rows":train_end,"validation_rows":validation_end-train_end,"fit_rows":validation_end,"test_rows":len(y)-validation_end,"selected_iterations":int(selected_iterations),"feature_importance":dict(zip(["hour_sin","hour_cos","weekday","air_temperature_c"],map(float,importance.importances_mean))),"mae":mae(y[validation_end:],p),"rmse":rmse(y[validation_end:],p),"r2":r2(y[validation_end:],p),"baseline_mae":mae(y[validation_end:],baseline),"baseline_rmse":rmse(y[validation_end:],baseline),"baseline_r2":r2(y[validation_end:],baseline),"recent":[{"hour":i,"actual":float(a),"predicted":float(b)} for i,(a,b) in enumerate(zip(recent_actual,recent_pred))],"warning":"Meter/weather forecast only. ASHRAE does not identify thermal dynamics or HVAC/lighting submeter loads; separate thermal CSV is required."}
