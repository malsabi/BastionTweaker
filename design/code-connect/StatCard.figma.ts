// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-232
// source=src/Bastion.App/Controls/StatCard.xaml
// component=StatCard
import figma from 'figma'
const instance = figma.selectedInstance

const label = instance.getString('Label')
const value = instance.getString('Value')
const detail = instance.getString('Detail')

// Label, Value and Detail come from StatCardViewModel.
export default {
  example: figma.code`<!-- ${label}: ${value} (${detail}) -->
<controls:StatCard Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'stat-card',
  metadata: { nestable: true }
}
