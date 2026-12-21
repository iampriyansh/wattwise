"""Filter the competition's large inputs to a single building and metadata-derived site."""
import argparse
from pathlib import Path
import pandas as pd
p=argparse.ArgumentParser()
p.add_argument("dataset",type=Path)
p.add_argument("building",type=int)
p.add_argument("--output",type=Path,default=Path("data/ashrae"))
a=p.parse_args()
metadata=pd.read_csv(a.dataset/"building_metadata.csv")
site=metadata.loc[metadata.building_id==a.building,"site_id"]
if len(site)!=1: raise SystemExit("Building ID not found or ambiguous.")
site=int(site.iloc[0])
a.output.mkdir(parents=True,exist_ok=True)
out=a.output/"train.csv"
first=True
for chunk in pd.read_csv(a.dataset/"train.csv",chunksize=250000):
    chunk=chunk[(chunk.building_id==a.building)&(chunk.meter==0)]
    chunk.to_csv(out,mode="w" if first else "a",header=first,index=False)
    first=False
w=pd.read_csv(a.dataset/"weather_train.csv")
w[w.site_id==site].to_csv(a.output/"weather_train.csv",index=False)
print(f"Filtered files saved to {a.output}. Building ID {a.building}, site ID {site}.")
