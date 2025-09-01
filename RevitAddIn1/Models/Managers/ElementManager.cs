using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using RevitAddIn1.Models;

namespace RevitAddIn1.Models.Managers
{
    public static class ElementManager
    {
        public static void FocusOnElement(Clash clash)
        {
            if (clash.ElementToOpen == null || clash.ElementOfClash == null || clash.IntersectSolid == null)
                return;

            // Get document from the current context through StartupCommand
            var handler = RevitAddIn1.Commands.StartupCommand.Handler;
            if (handler?.SaveStateEventHandler?.Document == null) return;

            var document = handler.SaveStateEventHandler.Document;

            using (Transaction transaction = new Transaction(document, "Focus on Clash"))
            {
                try
                {
                    transaction.Start();

                    // Create a direct shape to highlight the clash
                    var directShape = DirectShape.CreateElement(document, new ElementId(BuiltInCategory.OST_GenericModel));
                    directShape.SetShape(new List<GeometryObject> { clash.IntersectSolid });
                    clash.Intersect = directShape;

                    // Create 3D view if needed
                    string viewName = $"{clash.ElementToOpen.Name}_{clash.ElementOfClash.Name}";
                    View3D? clashView = GetOrCreate3DView(document, viewName);

                    if (clashView != null)
                    {
                        // Get UIDocument for view operations
                        var uiDoc = new Autodesk.Revit.UI.UIDocument(document);
                        uiDoc.ActiveView = clashView;

                        List<ElementId> elementsToShow = new List<ElementId>
                        {
                            directShape.Id,
                            clash.ElementToOpen.Id
                        };

                        if (clashView.IsTemporaryHideIsolateActive())
                        {
                            clashView.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                        }

                        clashView.IsolateElementsTemporary(elementsToShow);
                        uiDoc.Selection.SetElementIds(new List<ElementId> { directShape.Id });
                        uiDoc.ShowElements(elementsToShow);
                    }

                    transaction.Commit();
                }
                catch (Exception)
                {
                    transaction.RollBack();
                }
            }
        }

        private static View3D? GetOrCreate3DView(Document doc, string viewName)
        {
            View3D? clashView = new FilteredElementCollector(doc)
                .OfClass(typeof(View3D))
                .Cast<View3D>()
                .FirstOrDefault(v => !v.IsTemplate && v.Name == viewName);

            if (clashView == null)
            {
                using (Transaction t = new Transaction(doc, "Create 3D View"))
                {
                    t.Start();
                    ViewFamilyType? viewFamilyType = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewFamilyType))
                        .Cast<ViewFamilyType>()
                        .FirstOrDefault(vft => vft.ViewFamily == ViewFamily.ThreeDimensional);

                    if (viewFamilyType != null)
                    {
                        clashView = View3D.CreateIsometric(doc, viewFamilyType.Id);
                        clashView.Name = viewName;
                    }
                    t.Commit();
                }
            }
            return clashView;
        }
    }
}