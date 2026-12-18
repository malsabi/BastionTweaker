// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-117
// source=src/Bastion.App/Controls/FindingRow.xaml
// component=FindingRow
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const path = instance.getString('Path')
const reason = instance.getString('Reason')
const size = instance.getString('Size')
const showOpenFolder = instance.getBoolean('Show open folder')

// Name, Path, Reason, SizeText and OpenFolderCommand come from FindingRowViewModel.
export default {
  example: figma.code`<!-- ${name} (${size}): ${path}. ${reason}${showOpenFolder ? ' [Open folder]' : ''} -->
<controls:FindingRow Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'finding-row',
  metadata: { nestable: true }
}
