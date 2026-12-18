// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-179
// source=src/Bastion.App/Views/SettingsPage.xaml
// component=SettingsCard
import figma from 'figma'
const instance = figma.selectedInstance

const header = instance.getString('Header')
const description = instance.getString('Description')
const showButton = instance.getBoolean('Show button')
const showToggle = instance.getBoolean('Show toggle')

// CommunityToolkit SettingsCard; the page sets Header and Description through x:Uid.
export default {
  example: figma.code`<toolkit:SettingsCard Header="${header}" Description="${description}">
  <toolkit:SettingsCard.HeaderIcon>
    <FontIcon Glyph="&#xE733;" />
  </toolkit:SettingsCard.HeaderIcon>${showButton ? figma.code`
  <Button Content="Add folder" MinWidth="120" />` : ''}${showToggle ? figma.code`
  <ToggleSwitch />` : ''}
</toolkit:SettingsCard>`,
  imports: ['xmlns:toolkit="using:CommunityToolkit.WinUI.Controls"'],
  id: 'settings-card',
  metadata: { nestable: true }
}
