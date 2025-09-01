using System;
using System.Windows;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Nice3point.Revit.Toolkit.External;
using RevitAddin1.ViewModels;
using RevitAddin1.Views;

namespace RevitAddIn1.Commands
{
    [UsedImplicitly]
    [Transaction(TransactionMode.Manual)]
    public class StartupCommand : ExternalCommand
    {
        public static RevitActionHandler? Handler { get; set; }

        public override void Execute()
        {
            try
            {
                Handler = new RevitActionHandler(Document);

                var viewModel = new MainWindowViewModel();
                var window = new MainWindow(viewModel);

                window.Show(UiApplication.MainWindowHandle);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error starting application: {ex.Message}");
            }
        }
    }

    public class RevitActionHandler
    {
        public SaveStateEventHandler SaveStateEventHandler { get; set; }
        private ExternalEvent RevitExternalEvent { get; set; }

        public RevitActionHandler(Document document)
        {
            SaveStateEventHandler = new SaveStateEventHandler(document);
            RevitExternalEvent = ExternalEvent.Create(SaveStateEventHandler);
        }

        public void RaiseEvent(Action action)
        {
            try
            {
                SaveStateEventHandler.TransactAction = action;
                RevitExternalEvent.Raise();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error raising Revit event: {ex.Message}");
            }
        }
    }

    public class SaveStateEventHandler : IExternalEventHandler
    {
        public Action? TransactAction;
        public Document Document { get; set; }
        private bool DocumentIsOpen { get; set; }

        public SaveStateEventHandler(Document document)
        {
            Document = document;
            DocumentIsOpen = true;
            Document.DocumentClosing += Document_DocumentClosing;
        }

        private void Document_DocumentClosing(object sender, Autodesk.Revit.DB.Events.DocumentClosingEventArgs e)
        {
            DocumentIsOpen = false;
        }

        public void Execute(UIApplication app)
        {
            if (DocumentIsOpen && TransactAction != null)
            {
                try
                {
                    TransactAction.Invoke();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error executing Revit action: {ex.Message}\n\nStack trace: {ex.StackTrace}");
                }
            }
        }

        public string GetName()
        {
            return "NAGA BIM Clash Detection";
        }
    }
}