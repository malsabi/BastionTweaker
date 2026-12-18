// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=51-510
// source=src/Bastion.App/Controls/HistoryRow.xaml
// component=HistoryRow
import figma from 'figma'
const instance = figma.selectedInstance

const title = instance.getString('Title')
const detail = instance.getString('Detail')
const time = instance.getString('Time')
const undo = instance.getEnum('Undo', {
  'Available': 'can be undone',
  'Done': 'undone',
  'Not available': "can't be undone",
})

// Title, DetailText, TimeText, CanUndo and StateText come from HistoryRowViewModel.
export default {
  example: figma.code`<!-- ${title} (${detail}, ${time}), ${undo} -->
<controls:HistoryRow Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'history-row',
  metadata: { nestable: true }
}
