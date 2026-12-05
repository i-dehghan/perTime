import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

class PerTimeApp extends StatelessWidget {
  const PerTimeApp({required this.title, super.key});

  final String title;

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: title,
    locale: const Locale('fa'),
    supportedLocales: const [Locale('fa')],
    localizationsDelegates: GlobalMaterialLocalizations.delegates,
    home: Scaffold(body: Center(child: Text(title))),
  );
}
