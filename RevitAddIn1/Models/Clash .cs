using System.ComponentModel;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;

namespace RevitAddIn1.Models
{
    public class Clash : INotifyPropertyChanged
    {
        #region NotifyProperty
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion

        public string Message { get; set; } = "";
        public Solid? SolidToOpen { get; set; }
        public Solid? IntersectSolid { get; set; }
        public Solid? SolidOfClash { get; set; }
        public Element? ElementToOpen { get; set; }
        public Element? ElementOfClash { get; set; }
        public Element? Intersect { get; set; }

        private bool _isSelected = true;
        public bool Selected
        {
            get { return _isSelected; }
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public string Distance1 { get; set; } = "0";
        public string Distance2 { get; set; } = "0";
        public string Distance3 { get; set; } = "0";
        public string Length1 { get; set; } = "0";
        public string Length2 { get; set; } = "0";
    }

    public enum Categories
    {
        OST_StructuralFraming,
        OST_Floors,
        OST_Walls,
        OST_PipeCurves,
        OST_DuctCurves
    }
}