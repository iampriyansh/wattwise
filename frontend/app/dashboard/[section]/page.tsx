import { notFound } from "next/navigation";
import { DigitalTwin } from "@/components/campus/DigitalTwin";
import { EnergyView } from "@/components/campus/EnergyViews";
import { Inventory } from "@/components/campus/Inventory";
import { Models, Notifications, Users } from "@/components/campus/Management";
import { RoomIntelligence } from "@/components/campus/RoomIntelligence";
import { Scenarios } from "@/components/campus/Scenarios";
import { Timetable } from "@/components/campus/Timetable";

export default async function Section({ params }: { params: Promise<{ section: string }> }) {
  const { section } = await params;
  switch (section) {
    case "buildings": case "rooms": case "equipment": case "settings": return <Inventory mode={section}/>;
    case "timetable": return <Timetable/>;
    case "analytics": case "reports": return <EnergyView mode={section}/>;
    case "twin": return <DigitalTwin/>;
    case "hvac": case "anomalies": case "recommendations": return <RoomIntelligence mode={section}/>;
    case "scenarios": return <Scenarios/>;
    case "datasets": case "training": case "performance": return <Models mode={section}/>;
    case "notifications": return <Notifications/>;
    case "users": return <Users/>;
    default: notFound();
  }
}
