# Code Connect

Parserless Code Connect templates that map the components on the Figma file's
Components page to the app's XAML controls:

| Figma component | XAML |
| --- | --- |
| [Drive card](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-218) | `Controls/DriveCard.xaml` |
| [Stat card](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-232) | `Controls/StatCard.xaml` |
| [Category group](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-351) | `Controls/CategoryGroup.xaml` |
| [Finding row](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-117) | `Controls/FindingRow.xaml` |
| [Startup row](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-377) | `Controls/StartupEntryRow.xaml` |
| [Result summary](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-391) | `Controls/ResultSummary.xaml` |
| [Settings card](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-179) | CommunityToolkit `SettingsCard` |
| [Path row](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-196) | `Controls/PathRow.xaml` |
| [Navigation pane](https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-156) | `NavigationView` in `Views/ShellWindow.xaml` |

Figma saves Code Connect mappings only for libraries on an Organization or
Enterprise plan, and the design file is on neither, so these templates are not
published yet. Each component's description in Figma names its XAML file. Once
the file is in such a library, publish with:

```
npx figma connect publish
```
