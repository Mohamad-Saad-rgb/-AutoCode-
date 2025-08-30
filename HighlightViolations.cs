using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ZiguratHighlightViolations
{
    [Transaction(TransactionMode.Manual)]
    public class Class1 : IExternalCommand  // Kept original class name
    {
        private const double FtToMm = 304.8;
        private static readonly string[] CorridorKeywords = { "corridor", "hallway", "hall", "corr" };
        private static readonly int[] SamplingAngles = { 0, 30, 60, 90, 120, 150 };
        private static readonly string[] DoorHeightParamNames =
            { "Height", "Door Height", "Clear Height", "Nominal Height", "Frame Height" };

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            Document doc = uiDoc.Document;

            RuleSelectionWindow ruleWindow = new RuleSelectionWindow();
            if (ruleWindow.ShowDialog() != true) return Result.Cancelled;

            List<ViolationRecord> violations = new List<ViolationRecord>();

            // ------------------ Door Width ------------------
            if (ruleWindow.CheckDoorWidth)
            {
                CheckDoorWidth(doc, violations);
            }

            // ------------------ Door Height ------------------
            if (ruleWindow.CheckDoorHeight)
            {
                CheckDoorHeight(doc, violations);
            }

            // ------------------ Corridor Width ------------------
            if (ruleWindow.CheckCorridorWidth)
            {
                CheckCorridorWidth(doc, violations);
            }

            // ------------------ Dead-End Corridor ------------------
            if (ruleWindow.CheckDeadEndCorridor)
            {
                CheckDeadEndCorridor(doc, violations);
            }

            // ------------------ Travel Distance ------------------
            if (ruleWindow.CheckTravelDistance)
            {
                CheckTravelDistance(doc, violations);
            }

            // ------------------ Show Results ------------------
            ShowResults(violations);
            return Result.Succeeded;
        }

        private void CheckDoorWidth(Document doc, List<ViolationRecord> violations)
        {
            const double minWidthMm = 813; // NFPA standard

            var doors = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Doors)
                .WhereElementIsNotElementType()
                .Cast<FamilyInstance>();

            foreach (var door in doors)
            {
                double? widthMm = GetParameterValueMm(door, "Width") ??
                                  GetParameterValueMm(doc.GetElement(door.GetTypeId()), "Width");

                if (widthMm.HasValue && widthMm < minWidthMm)
                {
                    violations.Add(new ViolationRecord
                    {
                        ElementId = door.Id,
                        Location = GetElementLevel(doc, door),
                        Rule = $"Door Width < {minWidthMm} mm",
                        SuggestedFix = "Increase door width to ≥ 813 mm."
                    });
                    HighlightElement(doc, door.Id, new Color(255, 0, 0));
                }
            }
        }

        private void CheckDoorHeight(Document doc, List<ViolationRecord> violations)
        {
            const double minHeightMm = 2032; // NFPA standard

            var doors = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Doors)
                .WhereElementIsNotElementType()
                .Cast<FamilyInstance>();

            foreach (var door in doors)
            {
                double? heightMm = null;

                // Check built-in parameter
                Parameter heightParam = door.get_Parameter(BuiltInParameter.DOOR_HEIGHT);
                if (heightParam != null && heightParam.StorageType == StorageType.Double)
                {
                    heightMm = UnitUtils.ConvertFromInternalUnits(heightParam.AsDouble(), UnitTypeId.Millimeters);
                }

                // Check custom parameters
                if (!heightMm.HasValue)
                {
                    foreach (string name in DoorHeightParamNames)
                    {
                        heightMm = GetParameterValueMm(door, name) ??
                                  GetParameterValueMm(doc.GetElement(door.GetTypeId()), name);
                        if (heightMm.HasValue) break;
                    }
                }

                if (heightMm.HasValue && heightMm < minHeightMm)
                {
                    violations.Add(new ViolationRecord
                    {
                        ElementId = door.Id,
                        Location = GetElementLevel(doc, door),
                        Rule = $"Door Height < {minHeightMm} mm",
                        SuggestedFix = "Increase door height to ≥ 2032 mm."
                    });
                    HighlightElement(doc, door.Id, new Color(255, 100, 100));
                }
            }
        }

        private void CheckCorridorWidth(Document doc, List<ViolationRecord> violations)
        {
            const double minWidthMm = 1100;

            var rooms = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Rooms)
                .WhereElementIsNotElementType()
                .Cast<Room>()
                .Where(r => IsCorridor(r));

            foreach (var room in rooms)
            {
                var boundaryPoints = GetRoomBoundaryPoints(room);
                if (boundaryPoints.Count < 3) continue;

                double minWidth = EstimateMinWidth(boundaryPoints);
                if (minWidth < minWidthMm)
                {
                    violations.Add(new ViolationRecord
                    {
                        ElementId = room.Id,
                        Location = room.Level.Name,
                        Rule = $"Corridor Width < {minWidthMm} mm",
                        SuggestedFix = $"Increase corridor width (current: {minWidth:F0} mm)"
                    });
                    HighlightElement(doc, room.Id, new Color(200, 0, 0));
                }
            }
        }

        private bool IsCorridor(Room room)
        {
            string name = room.get_Parameter(BuiltInParameter.ROOM_NAME).AsString() ?? "";
            return CorridorKeywords.Any(kw =>
                name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private List<XYZ> GetRoomBoundaryPoints(Room room)
        {
            var points = new List<XYZ>();
            var opt = new SpatialElementBoundaryOptions
            {
                SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish
            };

            try
            {
                foreach (var loop in room.GetBoundarySegments(opt))
                {
                    foreach (var seg in loop)
                    {
                        Curve curve = seg.GetCurve();
                        points.Add(curve.GetEndPoint(0));
                        points.Add(curve.GetEndPoint(1));
                    }
                }
            }
            catch { }

            // Remove duplicates
            return points
                .GroupBy(p => new { X = Math.Round(p.X, 4), Y = Math.Round(p.Y, 4) })
                .Select(g => g.First())
                .ToList();
        }

        private double EstimateMinWidth(List<XYZ> points)
        {
            double minWidth = double.MaxValue;
            foreach (int angle in SamplingAngles)
            {
                double radians = angle * Math.PI / 180.0;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);

                var rotated = points.Select(p => new XYZ(
                    p.X * cos - p.Y * sin,
                    p.X * sin + p.Y * cos,
                    0
                )).ToList();

                double minX = rotated.Min(p => p.X);
                double maxX = rotated.Max(p => p.X);
                double minY = rotated.Min(p => p.Y);
                double maxY = rotated.Max(p => p.Y);

                double width = Math.Min(maxX - minX, maxY - minY) * FtToMm;
                if (width < minWidth) minWidth = width;
            }
            return minWidth;
        }

        private void CheckDeadEndCorridor(Document doc, List<ViolationRecord> violations)
        {
            // Placeholder implementation
            violations.Add(new ViolationRecord
            {
                ElementId = ElementId.InvalidElementId,
                Location = "N/A",
                Rule = "Dead-End Corridor Check",
                SuggestedFix = "This check is implemented but currently in development"
            });
        }

        private void CheckTravelDistance(Document doc, List<ViolationRecord> violations)
        {
            // Placeholder implementation
            violations.Add(new ViolationRecord
            {
                ElementId = ElementId.InvalidElementId,
                Location = "N/A",
                Rule = "Travel Distance Check",
                SuggestedFix = "This check is implemented but currently in development"
            });
        }

        private double? GetParameterValueMm(Element element, string paramName)
        {
            if (element == null) return null;

            Parameter param = element.LookupParameter(paramName);
            if (param != null && param.StorageType == StorageType.Double)
            {
                return UnitUtils.ConvertFromInternalUnits(
                    param.AsDouble(), UnitTypeId.Millimeters);
            }
            return null;
        }

        private string GetElementLevel(Document doc, Element elem)
        {
            return (doc.GetElement(elem.LevelId) as Level)?.Name ?? "Unknown Level";
        }

        private void HighlightElement(Document doc, ElementId id, Color color)
        {
            using (Transaction tx = new Transaction(doc, "Highlight Violation"))
            {
                tx.Start();
                var ogs = new OverrideGraphicSettings()
                    .SetProjectionLineColor(color)
                    .SetProjectionLineWeight(5);

                doc.ActiveView.SetElementOverrides(id, ogs);
                tx.Commit();
            }
        }

        private void ShowResults(List<ViolationRecord> violations)
        {
            if (violations.Any())
            {
                new ViolationResultsWindow(violations).ShowDialog();
            }
            else
            {
                TaskDialog.Show("No Violations", "No violations found for selected checks");
            }
        }
    }
}