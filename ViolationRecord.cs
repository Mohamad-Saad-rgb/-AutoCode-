using Autodesk.Revit.DB;

namespace ZiguratHighlightViolations
{
    public class ViolationRecord
    {
        public ElementId ElementId { get; set; }
        public string Location { get; set; }
        public string Rule { get; set; }
        public string SuggestedFix { get; set; }
    }
}
