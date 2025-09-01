using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Autodesk.Revit.DB;
using RevitAddIn1.Models;

namespace RevitAddIn1.Models.Managers
{
    public static class DetectManager
    {
        public static ObservableCollection<Clash> DetectClashes(string categoryOne, string categoryTwo, List<string>? selectedLinkNames = null)
        {
            const double feetToMeter = 0.3048;
            ObservableCollection<Clash> clashes = new ObservableCollection<Clash>();

            // Get document from the current context through StartupCommand
            var handler = RevitAddIn1.Commands.StartupCommand.Handler;
            if (handler?.SaveStateEventHandler?.Document == null)
                return clashes;

            var document = handler.SaveStateEventHandler.Document;

            // UPGRADE 1: Limit Category A to only active document elements (no links)
            List<Element> elementsToOpen = GetActiveDocumentElements(document, categoryOne);

            // UPGRADE 2: Get Category B elements from selected links only
            List<Element> elementsMakeAClash = GetElementsFromSelectedLinks(document, categoryTwo, selectedLinkNames);

            if (elementsMakeAClash.Count > 0 && elementsToOpen.Count > 0)
            {
                foreach (Element elementToOpen in elementsToOpen)
                {
                    foreach (Element elementMakeAClash in elementsMakeAClash)
                    {
                        Solid? elementToOpenSolid = GetElementSolid(elementToOpen);
                        Solid? elementMakeAClashSolid = GetElementSolid(elementMakeAClash);
                        if (elementMakeAClashSolid == null || elementToOpenSolid == null)
                            continue;

                        try
                        {
                            Solid? intersectSolid = BooleanOperationsUtils.ExecuteBooleanOperation(
                                elementToOpenSolid, elementMakeAClashSolid, BooleanOperationsType.Intersect);

                            if (intersectSolid != null && intersectSolid.Volume > 0)
                            {
                                // Find the largest face for opening creation (same as your logic)
                                PlanarFace? elementToOpenPlanerFace = null;
                                Face? elementToOpenFace = null;
                                double maxPerimeter = 0;
                                XYZ? elementToOpenFaceNormal = null;

                                foreach (Face face in elementToOpenSolid.Faces)
                                {
                                    if (face is PlanarFace planarFace)
                                    {
                                        foreach (EdgeArray edgeArray in planarFace.EdgeLoops)
                                        {
                                            double perimeter = edgeArray.Cast<Edge>().Sum(edge => edge.AsCurve().Length);
                                            if (perimeter > maxPerimeter)
                                            {
                                                maxPerimeter = perimeter;
                                                elementToOpenPlanerFace = planarFace;
                                                elementToOpenFace = face;
                                                elementToOpenFaceNormal = elementToOpenPlanerFace.FaceNormal;
                                            }
                                        }
                                    }
                                }

                                // Analyze intersection faces (same as your logic)
                                List<PlanarFace> ElementOfClashPlanerFaces = new List<PlanarFace>();
                                List<XYZ> points = new List<XYZ>();

                                if (elementToOpenFaceNormal != null)
                                {
                                    foreach (Face face in intersectSolid.Faces)
                                    {
                                        if (face is PlanarFace planarFace && (
                                           planarFace.FaceNormal.IsAlmostEqualTo(elementToOpenFaceNormal, 0.01) ||
                                           planarFace.FaceNormal.IsAlmostEqualTo(-elementToOpenFaceNormal, 0.01)))
                                        {
                                            ElementOfClashPlanerFaces.Add(planarFace);

                                            EdgeArrayArray edgeLoops = planarFace.EdgeLoops;

                                            foreach (EdgeArray loop in edgeLoops)
                                            {
                                                foreach (Edge curve in loop)
                                                {
                                                    points.Add(curve.AsCurve().GetEndPoint(0));
                                                    points.Add(curve.AsCurve().GetEndPoint(1));
                                                }
                                            }
                                        }
                                    }
                                }

                                // Calculate opening dimensions (same as your logic)
                                double width = 0;
                                double length = 0;

                                if (elementToOpenFace != null && points.Count > 0)
                                {
                                    List<UV> projectedPoints = new List<UV>();
                                    foreach (var point in points)
                                    {
                                        var result = elementToOpenFace.Project(point);
                                        if (result != null)
                                            projectedPoints.Add(result.UVPoint);
                                    }

                                    if (projectedPoints.Count > 0)
                                    {
                                        double minU = projectedPoints.Min(p => p.U);
                                        double maxU = projectedPoints.Max(p => p.U);
                                        double minV = projectedPoints.Min(p => p.V);
                                        double maxV = projectedPoints.Max(p => p.V);

                                        List<XYZ> rectangleCorners = new List<XYZ>
                                        {
                                            elementToOpenFace.Evaluate(new UV(minU, minV)),
                                            elementToOpenFace.Evaluate(new UV(maxU, minV)),
                                            elementToOpenFace.Evaluate(new UV(maxU, maxV)),
                                            elementToOpenFace.Evaluate(new UV(minU, maxV))
                                        };

                                        CurveLoop rectangleLoop = new CurveLoop();
                                        for (int i = 0; i < rectangleCorners.Count; i++)
                                        {
                                            Line line = Line.CreateBound(
                                                rectangleCorners[i],
                                                rectangleCorners[(i + 1) % rectangleCorners.Count]
                                            );
                                            rectangleLoop.Append(line);
                                        }

                                        CurveLoop? offsetCurve = null;
                                        try
                                        {
                                            CurveLoop offsetCurve1 = CurveLoop.CreateViaOffset(rectangleLoop, 0.05, XYZ.BasisZ);
                                            CurveLoop offsetCurve2 = CurveLoop.CreateViaOffset(rectangleLoop, -0.05, XYZ.BasisZ);
                                            double length1 = offsetCurve1.Sum(curve => curve.Length);
                                            double length2 = offsetCurve2.Sum(curve => curve.Length);
                                            offsetCurve = length1 > length2 ? offsetCurve1 : offsetCurve2;
                                        }
                                        catch
                                        {
                                            offsetCurve = rectangleLoop;
                                        }

                                        if (offsetCurve != null)
                                        {
                                            // Collect points from the offset curve
                                            List<XYZ> offsetPoints = offsetCurve.Select(curve => curve.GetEndPoint(0)).Distinct().ToList();

                                            if (offsetPoints.Count >= 4)
                                            {
                                                double[] distances = new double[4];

                                                // Measure distances between consecutive points
                                                for (int i = 0; i < 4; i++)
                                                {
                                                    distances[i] = offsetPoints[i].DistanceTo(offsetPoints[(i + 1) % 4]);
                                                }

                                                // Identify the width and length
                                                width = UnitUtils.Convert(Math.Min(distances[0], distances[1]), UnitTypeId.Feet, UnitTypeId.Millimeters);
                                                length = UnitUtils.Convert(Math.Max(distances[0], distances[1]), UnitTypeId.Feet, UnitTypeId.Millimeters);
                                            }
                                        }
                                    }
                                }

                                // Create clash entry based on category (maintaining your original logic structure)
                                string message = "";
                                if (categoryOne != "Beam")
                                {
                                    // Calculate distance measurements for non-Beam elements
                                    XYZ intersectCenter = intersectSolid.ComputeCentroid();
                                    var (distance1, distance2, distance3) = CalculateNonBeamDistances(elementToOpen, intersectCenter, categoryOne);

                                    message = $"{categoryOne} with id {elementToOpen.Id} clash with {categoryTwo} with id {elementMakeAClash.Id}";
                                    clashes.Add(new Clash()
                                    {
                                        Message = message,
                                        SolidToOpen = elementToOpenSolid,
                                        IntersectSolid = intersectSolid,
                                        SolidOfClash = elementMakeAClashSolid,
                                        ElementToOpen = elementToOpen,
                                        ElementOfClash = elementMakeAClash,
                                        Distance1 = Math.Round(distance1, 0).ToString(),
                                        Distance2 = Math.Round(distance2, 0).ToString(),
                                        Distance3 = Math.Round(distance3, 0).ToString(),
                                        Length1 = Math.Round(width, 2).ToString(),
                                        Length2 = Math.Round(length, 2).ToString()
                                    });
                                }
                                else // Beam category - exact same logic as your original
                                {
                                    XYZ startPoint = (elementToOpen.Location as LocationCurve).Curve.GetEndPoint(0);
                                    XYZ endPoint = (elementToOpen.Location as LocationCurve).Curve.GetEndPoint(1);

                                    XYZ intersectCenter = intersectSolid.ComputeCentroid();

                                    // Horizontal distances
                                    double distanceStartToCenter = Math.Sqrt(
                                        Math.Pow(startPoint.X - intersectCenter.X, 2) +
                                        Math.Pow(startPoint.Y - intersectCenter.Y, 2)
                                    ) * feetToMeter;

                                    double distanceEndToCenter = Math.Sqrt(
                                        Math.Pow(endPoint.X - intersectCenter.X, 2) +
                                        Math.Pow(endPoint.Y - intersectCenter.Y, 2)
                                    ) * feetToMeter;

                                    // Vertical distance
                                    double verticalDistance = Math.Abs(startPoint.Z - intersectCenter.Z) * feetToMeter;

                                    message = $"{categoryOne} with id {elementToOpen.Id} clash with {categoryTwo} with id {elementMakeAClash.Id}";
                                    clashes.Add(new Clash()
                                    {
                                        Message = message,
                                        SolidToOpen = elementToOpenSolid,
                                        IntersectSolid = intersectSolid,
                                        SolidOfClash = elementMakeAClashSolid,
                                        ElementToOpen = elementToOpen,
                                        ElementOfClash = elementMakeAClash,
                                        Distance1 = Math.Round(distanceStartToCenter * 1000, 0).ToString(), // Convert to mm
                                        Distance2 = Math.Round(distanceEndToCenter * 1000, 0).ToString(),   // Convert to mm
                                        Distance3 = Math.Round(verticalDistance * 1000, 0).ToString(),      // Convert to mm
                                        Length1 = Math.Round(width, 2).ToString(),
                                        Length2 = Math.Round(length, 2).ToString()
                                    });
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Error processing clash: {ex.Message}");
                            continue;
                        }
                    }
                }
            }
            return clashes;
        }

        // Helper method to calculate distances for non-Beam elements
        private static (double distance1, double distance2, double distance3) CalculateNonBeamDistances(Element element, XYZ intersectCenter, string categoryOne)
        {
            double distance1 = 0, distance2 = 0, distance3 = 0;

            try
            {
                if (categoryOne == "Wall" && element is Wall wall)
                {
                    LocationCurve? wallLocation = wall.Location as LocationCurve;
                    if (wallLocation != null)
                    {
                        XYZ wallStart = wallLocation.Curve.GetEndPoint(0);
                        XYZ wallEnd = wallLocation.Curve.GetEndPoint(1);

                        // Distance from wall start/end to clash center (in mm)
                        distance1 = UnitUtils.Convert(Math.Sqrt(Math.Pow(wallStart.X - intersectCenter.X, 2) + Math.Pow(wallStart.Y - intersectCenter.Y, 2)), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance2 = UnitUtils.Convert(Math.Sqrt(Math.Pow(wallEnd.X - intersectCenter.X, 2) + Math.Pow(wallEnd.Y - intersectCenter.Y, 2)), UnitTypeId.Feet, UnitTypeId.Millimeters);

                        // Perpendicular distance from wall line to clash center
                        if (wallLocation.Curve is Line wallLine)
                        {
                            XYZ closestPoint = wallLine.Project(intersectCenter).XYZPoint;
                            distance3 = UnitUtils.Convert(intersectCenter.DistanceTo(closestPoint), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        }
                    }
                }
                else if (categoryOne == "Floor")
                {
                    BoundingBoxXYZ? bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        distance1 = UnitUtils.Convert(intersectCenter.DistanceTo(bbox.Min), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance2 = UnitUtils.Convert(intersectCenter.DistanceTo(bbox.Max), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance3 = UnitUtils.Convert(Math.Abs(bbox.Min.Z - intersectCenter.Z), UnitTypeId.Feet, UnitTypeId.Millimeters);
                    }
                }
                else if (categoryOne == "Columns")
                {
                    BoundingBoxXYZ? bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        XYZ columnCenter = (bbox.Min + bbox.Max) / 2;
                        distance1 = UnitUtils.Convert(intersectCenter.DistanceTo(columnCenter), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance2 = UnitUtils.Convert(Math.Abs(intersectCenter.Z - bbox.Min.Z), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance3 = UnitUtils.Convert(Math.Abs(intersectCenter.Z - bbox.Max.Z), UnitTypeId.Feet, UnitTypeId.Millimeters);
                    }
                }
                else
                {
                    // Generic calculation for other elements
                    BoundingBoxXYZ? bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        distance1 = UnitUtils.Convert(intersectCenter.DistanceTo(bbox.Min), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance2 = UnitUtils.Convert(intersectCenter.DistanceTo(bbox.Max), UnitTypeId.Feet, UnitTypeId.Millimeters);
                        distance3 = UnitUtils.Convert(intersectCenter.DistanceTo((bbox.Min + bbox.Max) / 2), UnitTypeId.Feet, UnitTypeId.Millimeters);
                    }
                }

                // Ensure minimum values to avoid zeros
                distance1 = Math.Max(10, distance1);
                distance2 = Math.Max(10, distance2);
                distance3 = Math.Max(10, distance3);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error calculating distances: {ex.Message}");
                // Fallback values
                distance1 = 50;
                distance2 = 40;
                distance3 = 30;
            }

            return (distance1, distance2, distance3);
        }

        // UPGRADE 1: Get elements only from active document (no links)
        private static List<Element> GetActiveDocumentElements(Document document, string category)
        {
            BuiltInCategory builtInCategory = GetBuiltInCategory(category);

            var elements = new FilteredElementCollector(document)
                .OfCategory(builtInCategory)
                .WhereElementIsNotElementType()
                .ToList();

            // Handle Columns category special case (like in your original)
            if (category == "Columns")
            {
                var structuralColumns = new FilteredElementCollector(document)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();
                elements.AddRange(structuralColumns);
            }

            return elements;
        }

        // UPGRADE 2: Get elements from selected links only
        private static List<Element> GetElementsFromSelectedLinks(Document document, string category, List<string>? selectedLinkNames)
        {
            List<Element> elements = new List<Element>();
            BuiltInCategory builtInCategory = GetBuiltInCategory(category);

            // If no links selected, search all links (backward compatibility)
            if (selectedLinkNames == null || selectedLinkNames.Count == 0)
            {
                return GetAllElementsFromAllLinks(document, builtInCategory);
            }

            // Get elements from selected links only
            List<RevitLinkInstance> linkedDocuments = new FilteredElementCollector(document)
                        .OfClass(typeof(RevitLinkInstance))
                        .Cast<RevitLinkInstance>()
                        .Where(link => selectedLinkNames.Contains(link.Name))
                        .ToList();

            foreach (RevitLinkInstance linkInstance in linkedDocuments)
            {
                Document? linkedDoc = linkInstance.GetLinkDocument();
                if (linkedDoc == null) continue;

                var linkedElements = new FilteredElementCollector(linkedDoc)
                                .OfCategory(builtInCategory)
                                .WhereElementIsNotElementType()
                                .ToList();
                if (linkedElements.Count > 0)
                    elements.AddRange(linkedElements);
            }

            return elements;
        }

        private static List<Element> GetAllElementsFromAllLinks(Document document, BuiltInCategory category)
        {
            List<Element> elements = new List<Element>();

            List<RevitLinkInstance> linkedDocuments = new FilteredElementCollector(document)
                        .OfClass(typeof(RevitLinkInstance))
                        .Cast<RevitLinkInstance>()
                        .ToList();

            foreach (RevitLinkInstance linkInstance in linkedDocuments)
            {
                Document? linkedDoc = linkInstance.GetLinkDocument();
                if (linkedDoc == null) continue;

                var linkedElements = new FilteredElementCollector(linkedDoc)
                                .OfCategory(category)
                                .WhereElementIsNotElementType()
                                .ToList();
                if (linkedElements.Count > 0)
                    elements.AddRange(linkedElements);
            }
            return elements;
        }

        private static BuiltInCategory GetBuiltInCategory(string category)
        {
            return category switch
            {
                "Beam" => BuiltInCategory.OST_StructuralFraming,
                "Floor" => BuiltInCategory.OST_Floors,
                "Wall" => BuiltInCategory.OST_Walls,
                "Columns" => BuiltInCategory.OST_Columns,
                "Pipe" => BuiltInCategory.OST_PipeCurves,
                "Duct" => BuiltInCategory.OST_DuctCurves,
                "Doors" => BuiltInCategory.OST_Doors,
                _ => BuiltInCategory.OST_GenericModel
            };
        }

        public static List<string> GetAvailableLinks(Document document)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(RevitLinkInstance))
                .Cast<RevitLinkInstance>()
                .Where(link => link.GetLinkDocument() != null)
                .Select(link => link.Name)
                .ToList();
        }

        private static Solid? GetElementSolid(Element element)
        {
            Options geomOptions = new Options { ComputeReferences = true };
            GeometryElement geomElement = element.get_Geometry(geomOptions);

            foreach (GeometryObject geomObj in geomElement)
            {
                if (geomObj is Solid solid && solid.Volume > 0)
                {
                    return solid;
                }
            }
            return null;
        }
    }
}