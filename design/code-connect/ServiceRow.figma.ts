// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=50-2484
// source=src/Bastion.App/Controls/ServiceRow.xaml
// component=ServiceRow
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const publisher = instance.getString('Publisher')
const editable = instance.getEnum('Editable', { 'True': true, 'False': false })
const running = instance.getEnum('Running', { 'True': 'Running', 'False': 'Stopped' })

// Name, Publisher, the state, the recommendation, the start type and Start or Stop come
// from ServiceRowViewModel. Windows services are shown read-only (Editable=False).
export default {
  example: figma.code`<!-- ${name} (${publisher}), ${running} -->
<controls:ServiceRow Item="{x:Bind}"${editable ? '' : ' IsEditable="False"'} />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'service-row',
  metadata: { nestable: true }
}
