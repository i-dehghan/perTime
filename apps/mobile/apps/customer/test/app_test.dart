import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:pertime_customer/main.dart' as app;

void main() {
  testWidgets('renders the Persian title right-to-left', (tester) async {
    app.main();
    await tester.pumpAndSettle();
    final title = find.text(app.appTitle);
    expect(title, findsOneWidget);
    expect(Directionality.of(tester.element(title)), TextDirection.rtl);
  });
}
