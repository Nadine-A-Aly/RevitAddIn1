using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using RevitAddIn1.Models;
using System.Windows;

namespace RevitAddIn1.Models.Managers
{
    public static class ReportManager
    {
        public static void GenerateClashReport(IEnumerable<Clash> clashes, string projectName = "Revit Project")
        {
            var saveDialog = new SaveFileDialog
            {
                Filter = "HTML Report (*.html)|*.html|CSV File (*.csv)|*.csv|Text File (*.txt)|*.txt",
                DefaultExt = "html",
                FileName = $"Clash_Report_{DateTime.Now:yyyyMMdd_HHmmss}"
            };

            if (saveDialog.ShowDialog() == true)
            {
                try
                {
                    string extension = Path.GetExtension(saveDialog.FileName).ToLower();

                    switch (extension)
                    {
                        case ".html":
                            GenerateHtmlReport(clashes, saveDialog.FileName, projectName);
                            break;
                        case ".csv":
                            GenerateCsvReport(clashes, saveDialog.FileName);
                            break;
                        case ".txt":
                            GenerateTextReport(clashes, saveDialog.FileName, projectName);
                            break;
                    }

                    MessageBox.Show($"Report successfully generated: {saveDialog.FileName}", "Report Generated",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    // Optionally open the file
                    if (MessageBox.Show("Would you like to open the report?", "Open Report",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = saveDialog.FileName,
                            UseShellExecute = true
                        });
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error generating report: {ex.Message}", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static void GenerateHtmlReport(IEnumerable<Clash> clashes, string filePath, string projectName)
        {
            var clashList = clashes.ToList();
            var html = new StringBuilder();

            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html>");
            html.AppendLine("<head>");
            html.AppendLine("<meta charset='utf-8'>");
            html.AppendLine($"<title>Clash Detection Report - {projectName}</title>");
            html.AppendLine("<style>");
            html.AppendLine(GetHtmlStyles());
            html.AppendLine("</style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            // Header
            html.AppendLine("<div class='header'>");
            html.AppendLine("<h1>NAGA BIM - Advanced Clash Detection Report</h1>");
            html.AppendLine($"<h2>{projectName}</h2>");
            html.AppendLine($"<p class='date'>Generated on: {DateTime.Now:MMMM dd, yyyy 'at' HH:mm:ss}</p>");
            html.AppendLine("</div>");

            // Summary Section
            html.AppendLine("<div class='summary'>");
            html.AppendLine("<h3>Summary</h3>");
            html.AppendLine("<div class='summary-grid'>");
            html.AppendLine($"<div class='summary-item'><strong>Total Clashes:</strong> {clashList.Count}</div>");
            html.AppendLine($"<div class='summary-item'><strong>Selected Clashes:</strong> {clashList.Count(c => c.Selected)}</div>");

            var categories = clashList.Select(c => GetCategoryFromMessage(c.Message)).GroupBy(c => c);
            html.AppendLine("<div class='summary-item'><strong>Category Breakdown:</strong>");
            foreach (var group in categories)
            {
                html.AppendLine($"<br>&nbsp;&nbsp;• {group.Key}: {group.Count()} clashes");
            }
            html.AppendLine("</div>");
            html.AppendLine("</div>");
            html.AppendLine("</div>");

            // Statistics Section
            if (clashList.Any())
            {
                html.AppendLine("<div class='statistics'>");
                html.AppendLine("<h3>Distance Statistics</h3>");
                html.AppendLine("<div class='stats-grid'>");

                AddStatistic(html, "Distance 1", clashList.Select(c => ParseDouble(c.Distance1)));
                AddStatistic(html, "Distance 2", clashList.Select(c => ParseDouble(c.Distance2)));
                AddStatistic(html, "Distance 3", clashList.Select(c => ParseDouble(c.Distance3)));

                html.AppendLine("</div>");
                html.AppendLine("</div>");
            }

            // Detailed Clash Table
            html.AppendLine("<div class='clash-table'>");
            html.AppendLine("<h3>Detailed Clash Information</h3>");
            html.AppendLine("<table>");
            html.AppendLine("<thead>");
            html.AppendLine("<tr>");
            html.AppendLine("<th>ID</th>");
            html.AppendLine("<th>Status</th>");
            html.AppendLine("<th>Description</th>");
            html.AppendLine("<th>Distance 1</th>");
            html.AppendLine("<th>Distance 2</th>");
            html.AppendLine("<th>Distance 3</th>");
            html.AppendLine("<th>Length 1</th>");
            html.AppendLine("<th>Length 2</th>");
            html.AppendLine("</tr>");
            html.AppendLine("</thead>");
            html.AppendLine("<tbody>");

            for (int i = 0; i < clashList.Count; i++)
            {
                var clash = clashList[i];
                string statusClass = clash.Selected ? "selected" : "not-selected";
                string statusText = clash.Selected ? "Selected" : "Not Selected";

                html.AppendLine($"<tr class='{statusClass}'>");
                html.AppendLine($"<td>{i + 1}</td>");
                html.AppendLine($"<td><span class='status {statusClass}'>{statusText}</span></td>");
                html.AppendLine($"<td>{clash.Message}</td>");
                html.AppendLine($"<td class='number'>{clash.Distance1}</td>");
                html.AppendLine($"<td class='number'>{clash.Distance2}</td>");
                html.AppendLine($"<td class='number'>{clash.Distance3}</td>");
                html.AppendLine($"<td class='number'>{clash.Length1}</td>");
                html.AppendLine($"<td class='number'>{clash.Length2}</td>");
                html.AppendLine("</tr>");
            }

            html.AppendLine("</tbody>");
            html.AppendLine("</table>");
            html.AppendLine("</div>");

            // Footer
            html.AppendLine("<div class='footer'>");
            html.AppendLine("<p>Generated by NAGA BIM Advanced Clash Detector</p>");
            html.AppendLine($"<p>Report contains {clashList.Count} clash(es) found during detection analysis.</p>");
            html.AppendLine("</div>");

            html.AppendLine("</body>");
            html.AppendLine("</html>");

            File.WriteAllText(filePath, html.ToString());
        }

        private static void GenerateCsvReport(IEnumerable<Clash> clashes, string filePath)
        {
            var csv = new StringBuilder();

            // Header
            csv.AppendLine("ID,Status,Description,Distance1,Distance2,Distance3,Length1,Length2,Generated");

            var clashList = clashes.ToList();
            for (int i = 0; i < clashList.Count; i++)
            {
                var clash = clashList[i];
                csv.AppendLine($"{i + 1}," +
                              $"{(clash.Selected ? "Selected" : "Not Selected")}," +
                              $"\"{clash.Message}\"," +
                              $"{clash.Distance1}," +
                              $"{clash.Distance2}," +
                              $"{clash.Distance3}," +
                              $"{clash.Length1}," +
                              $"{clash.Length2}," +
                              $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            }

            File.WriteAllText(filePath, csv.ToString());
        }

        private static void GenerateTextReport(IEnumerable<Clash> clashes, string filePath, string projectName)
        {
            var report = new StringBuilder();
            var clashList = clashes.ToList();

            report.AppendLine("=================================================================");
            report.AppendLine("              NAGA BIM - CLASH DETECTION REPORT");
            report.AppendLine("=================================================================");
            report.AppendLine();
            report.AppendLine($"Project: {projectName}");
            report.AppendLine($"Generated: {DateTime.Now:MMMM dd, yyyy 'at' HH:mm:ss}");
            report.AppendLine($"Total Clashes Found: {clashList.Count}");
            report.AppendLine($"Selected Clashes: {clashList.Count(c => c.Selected)}");
            report.AppendLine();

            if (clashList.Any())
            {
                report.AppendLine("SUMMARY BY CATEGORY:");
                report.AppendLine("-----------------------------------------------------------------");
                var categories = clashList.Select(c => GetCategoryFromMessage(c.Message)).GroupBy(c => c);
                foreach (var group in categories)
                {
                    report.AppendLine($"{group.Key}: {group.Count()} clashes");
                }
                report.AppendLine();

                report.AppendLine("DETAILED CLASH LIST:");
                report.AppendLine("-----------------------------------------------------------------");

                for (int i = 0; i < clashList.Count; i++)
                {
                    var clash = clashList[i];
                    report.AppendLine($"Clash #{i + 1}:");
                    report.AppendLine($"  Status: {(clash.Selected ? "Selected" : "Not Selected")}");
                    report.AppendLine($"  Description: {clash.Message}");
                    report.AppendLine($"  Distance 1: {clash.Distance1}");
                    report.AppendLine($"  Distance 2: {clash.Distance2}");
                    report.AppendLine($"  Distance 3: {clash.Distance3}");
                    report.AppendLine($"  Length 1: {clash.Length1}");
                    report.AppendLine($"  Length 2: {clash.Length2}");
                    report.AppendLine();
                }
            }
            else
            {
                report.AppendLine("No clashes found in the current detection.");
            }

            report.AppendLine("=================================================================");
            report.AppendLine("           Report generated by NAGA BIM Clash Detector");
            report.AppendLine("=================================================================");

            File.WriteAllText(filePath, report.ToString());
        }

        private static void AddStatistic(StringBuilder html, string name, IEnumerable<double> values)
        {
            var validValues = values.Where(v => v > 0).ToList();
            if (validValues.Any())
            {
                html.AppendLine($"<div class='stat-item'>");
                html.AppendLine($"<strong>{name}:</strong>");
                html.AppendLine($"<br>Min: {validValues.Min():F1}");
                html.AppendLine($"<br>Max: {validValues.Max():F1}");
                html.AppendLine($"<br>Avg: {validValues.Average():F1}");
                html.AppendLine($"</div>");
            }
        }

        private static double ParseDouble(string value)
        {
            return double.TryParse(value, out double result) ? result : 0;
        }

        private static string GetCategoryFromMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return "Unknown";

            var parts = message.Split(' ');
            if (parts.Length > 0)
                return parts[0];

            return "Unknown";
        }

        private static string GetHtmlStyles()
        {
            return @"
                body { 
                    font-family: 'Segoe UI', Arial, sans-serif; 
                    margin: 0; padding: 20px; 
                    background-color: #f5f5f5; 
                    line-height: 1.6;
                }
                .header { 
                    background: linear-gradient(135deg, #2D5A5A, #1A3333);
                    color: white; 
                    padding: 30px; 
                    text-align: center; 
                    margin-bottom: 30px;
                    border-radius: 10px;
                    box-shadow: 0 4px 6px rgba(0,0,0,0.1);
                }
                .header h1 { margin: 0; font-size: 2.5em; font-weight: bold; }
                .header h2 { margin: 10px 0; font-size: 1.5em; opacity: 0.9; }
                .date { margin: 15px 0 0 0; font-size: 1.1em; opacity: 0.8; }
                .summary, .statistics, .clash-table { 
                    background: white; 
                    margin: 20px 0; 
                    padding: 25px; 
                    border-radius: 8px;
                    box-shadow: 0 2px 4px rgba(0,0,0,0.1);
                }
                .summary h3, .statistics h3, .clash-table h3 { 
                    color: #2D5A5A; 
                    border-bottom: 3px solid #2D5A5A; 
                    padding-bottom: 10px; 
                    margin-top: 0;
                }
                .summary-grid, .stats-grid { 
                    display: grid; 
                    grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); 
                    gap: 20px; 
                    margin-top: 20px;
                }
                .summary-item, .stat-item { 
                    padding: 15px; 
                    background: #f8f9fa; 
                    border-left: 4px solid #2D5A5A; 
                    border-radius: 4px;
                }
                table { 
                    width: 100%; 
                    border-collapse: collapse; 
                    margin-top: 20px;
                }
                th { 
                    background: #2D5A5A; 
                    color: white; 
                    padding: 12px 8px; 
                    text-align: left;
                    font-weight: bold;
                }
                td { 
                    padding: 10px 8px; 
                    border-bottom: 1px solid #ddd;
                }
                .number { 
                    text-align: center; 
                    font-weight: bold; 
                    font-family: 'Courier New', monospace;
                }
                .selected { background-color: #e8f5e8; }
                .not-selected { background-color: #fff3cd; }
                .status.selected { 
                    color: #28a745; 
                    font-weight: bold;
                }
                .status.not-selected { 
                    color: #ffc107; 
                    font-weight: bold;
                }
                .footer { 
                    text-align: center; 
                    margin-top: 40px; 
                    padding: 20px; 
                    color: #666; 
                    border-top: 1px solid #ddd;
                }
                tr:hover { background-color: #f8f9fa; }
            ";
        }
    }
}