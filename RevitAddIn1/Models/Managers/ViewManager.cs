using Autodesk.Revit.DB;
using System.Linq;

namespace RevitAddIn1.Models.Managers
{
    public static class ViewManager
    {
        public static View3D GetOrCreate3DView(Document doc, string viewName)
        {
            View3D clashView = new FilteredElementCollector(doc)
                .OfClass(typeof(View3D))
                .Cast<View3D>()
                .FirstOrDefault(v => !v.IsTemplate && v.Name == viewName);

            if (clashView == null)
            {
                using (Transaction t = new Transaction(doc, "Create 3D View"))
                {
                    t.Start();
                    ViewFamilyType viewFamilyType = new FilteredElementCollector(doc)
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