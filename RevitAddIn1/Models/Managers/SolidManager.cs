using Autodesk.Revit.DB;

namespace RevitAddIn1.Models.Managers
{
    public static class SolidManager
    {
        public static Solid? GetElementSolid(Element element)
        {
            Options geomOptions = new Options { ComputeReferences = true };
            GeometryElement geomElement = element.get_Geometry(geomOptions);
            Solid? elementToOpenSolid = null;

            foreach (GeometryObject geomObj in geomElement)
            {
                if (geomObj is Solid solid && solid.Volume > 0)
                {
                    elementToOpenSolid = solid;
                    break;
                }
            }
            return elementToOpenSolid;
        }
    }
}