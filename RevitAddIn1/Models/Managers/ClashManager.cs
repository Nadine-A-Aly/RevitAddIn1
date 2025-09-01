using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using RevitAddIn1.Models;

namespace RevitAddIn1.Models.Managers
{
    public static class ClashManager
    {
        public static void SolveClash(Clash clash)
        {
            // Get document from the current context through StartupCommand
            var handler = RevitAddIn1.Commands.StartupCommand.Handler;
            if (handler?.SaveStateEventHandler?.Document == null) return;

            var document = handler.SaveStateEventHandler.Document;

            if (clash.ElementToOpen == null || clash.ElementOfClash == null) return;

            Solid? elementToOpenSolid = GetElementSolid(clash.ElementToOpen);
            Solid? elementMakeAClashSolid = GetElementSolid(clash.ElementOfClash);

            if (elementToOpenSolid == null || elementMakeAClashSolid == null) return;

            Solid? intersectSolid = BooleanOperationsUtils.ExecuteBooleanOperation(
                               elementToOpenSolid, elementMakeAClashSolid, BooleanOperationsType.Intersect);

            if (intersectSolid == null) return;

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

            if (elementToOpenFaceNormal == null || elementToOpenFace == null) return;

            List<XYZ> points = new List<XYZ>();

            foreach (Face face in intersectSolid.Faces)
            {
                if (face is PlanarFace planarFace && (
                   planarFace.FaceNormal.IsAlmostEqualTo(elementToOpenFaceNormal, 0.01) ||
                   planarFace.FaceNormal.IsAlmostEqualTo(-elementToOpenFaceNormal, 0.01)))
                {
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

            if (!points.Any()) return;

            List<UV> projectedPoints = new List<UV>();
            foreach (var point in points)
            {
                var result = elementToOpenFace.Project(point);
                if (result != null)
                    projectedPoints.Add(result.UVPoint);
            }

            if (!projectedPoints.Any()) return;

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

            CurveArray curveArray = new CurveArray();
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
                foreach (Curve curve in offsetCurve)
                {
                    curveArray.Append(curve);
                }
            }

            using (Transaction transaction = new Transaction(document, "Create Opening"))
            {
                try
                {
                    transaction.Start();

                    if (clash.ElementToOpen is Floor)
                    {
                        document.Create.NewOpening(clash.ElementToOpen, curveArray, true);
                    }
                    else if (clash.ElementToOpen is Wall wall)
                    {
                        UV minUV = new UV(
                            projectedPoints.Min(p => p.U),
                            projectedPoints.Min(p => p.V)
                        );

                        UV maxUV = new UV(
                            projectedPoints.Max(p => p.U),
                            projectedPoints.Max(p => p.V)
                        );

                        XYZ minPoint = elementToOpenFace.Evaluate(minUV);
                        XYZ maxPoint = elementToOpenFace.Evaluate(maxUV);

                        document.Create.NewOpening(wall, minPoint, maxPoint);
                    }
                    else
                    {
                        try
                        {
                            document.Create.NewOpening(clash.ElementToOpen, curveArray, Autodesk.Revit.Creation.eRefFace.CenterY);
                        }
                        catch
                        {
                            document.Create.NewOpening(clash.ElementToOpen, curveArray, Autodesk.Revit.Creation.eRefFace.CenterX);
                        }
                    }

                    if (clash.Intersect != null)
                    {
                        document.Delete(clash.Intersect.Id);
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.RollBack();
                }
            }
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