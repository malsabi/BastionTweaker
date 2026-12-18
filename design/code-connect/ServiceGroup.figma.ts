// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=51-2602
// source=src/Bastion.App/Views/ServicesPage.xaml
// component=ServicesPage (Service group)
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Group name')
const summary = instance.getString('Summary')

// Each group card is an item of the Groups list in ServicesPage.xaml, bound to
// ServiceGroupViewModel: Name, SummaryText, StartAllCommand and StopAllCommand.
export default {
  example: figma.code`<!-- ${name}: ${summary} -->
<!-- See the Groups ItemsRepeater in Views/ServicesPage.xaml (DataTemplate x:DataType="vm:ServiceGroupViewModel"). -->`,
  id: 'service-group',
  metadata: { nestable: false }
}
