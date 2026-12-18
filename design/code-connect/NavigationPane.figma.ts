// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-156
// source=src/Bastion.App/Views/ShellWindow.xaml
// component=NavigationView
import figma from 'figma'
const instance = figma.selectedInstance

// The shell's NavigationView: Home, Clean and Startup as menu items, Settings as the
// built-in settings item at the bottom.
export default {
  example: figma.code`<NavigationView x:Name="ShellNavigationView" PaneDisplayMode="Left" OpenPaneLength="280" IsBackButtonVisible="Collapsed">
  <NavigationView.MenuItems>
    <NavigationViewItem x:Uid="NavHome" Tag="Home">
      <NavigationViewItem.Icon>
        <FontIcon Glyph="&#xE80F;" />
      </NavigationViewItem.Icon>
    </NavigationViewItem>
    <NavigationViewItem x:Uid="NavClean" Tag="Clean">
      <NavigationViewItem.Icon>
        <FontIcon Glyph="&#xEA99;" />
      </NavigationViewItem.Icon>
    </NavigationViewItem>
    <NavigationViewItem x:Uid="NavStartup" Tag="Startup">
      <NavigationViewItem.Icon>
        <FontIcon Glyph="&#xE945;" />
      </NavigationViewItem.Icon>
    </NavigationViewItem>
  </NavigationView.MenuItems>
  <Frame x:Name="ContentFrame" />
</NavigationView>`,
  id: 'navigation-pane',
  metadata: { nestable: false }
}
