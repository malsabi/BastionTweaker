// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=51-546
// source=src/Bastion.App/Views/ServicesPage.xaml
// component=ServicesPage (Changes bar)
import figma from 'figma'
const instance = figma.selectedInstance

const count = instance.getString('Count')

// The Changes bar is part of ServicesPage.xaml; ServicesViewModel holds the pending start
// type changes, their count and the Discard and Apply commands.
export default {
  example: figma.code`<!-- Changes bar: ${count} -->
<!-- See the Changes bar in Views/ServicesPage.xaml, bound to ServicesViewModel.HasChanges, ChangesText, DiscardCommand and ApplyCommand. -->`,
  id: 'changes-bar',
  metadata: { nestable: false }
}
