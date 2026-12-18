// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-196
// source=src/Bastion.App/Controls/PathRow.xaml
// component=PathRow
import figma from 'figma'
const instance = figma.selectedInstance

const path = instance.getString('Path')

// Path, Text (path plus note), CanRemove and RemoveCommand come from PathRowViewModel.
export default {
  example: figma.code`<!-- ${path} -->
<controls:PathRow Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'path-row',
  metadata: { nestable: true }
}
