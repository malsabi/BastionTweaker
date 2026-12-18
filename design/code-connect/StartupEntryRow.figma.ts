// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-377
// source=src/Bastion.App/Controls/StartupEntryRow.xaml
// component=StartupEntryRow
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const command = instance.getString('Command')
const publisher = instance.getString('Publisher')
const source = instance.getString('Source')
const needsAdministrator = instance.getBoolean('Needs administrator')

// Name, Command, Publisher, SourceText, NeedsAdministrator (the shield) and IsEnabled come
// from StartupEntryViewModel; the icon is loaded from ExecutablePath.
export default {
  example: figma.code`<!-- ${name} (${publisher}, ${source})${needsAdministrator ? ', needs administrator' : ''}: ${command} -->
<controls:StartupEntryRow Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'startup-entry-row',
  metadata: { nestable: true }
}
