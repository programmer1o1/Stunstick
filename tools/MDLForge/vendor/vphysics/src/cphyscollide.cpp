#include "cphyscollide.h"

// Turn off Valve's min/max macros before using std::min/std::max (see
// tier0/valve_minmax_on.h). Required for MSVC builds to compile.
#include "tier0/valve_minmax_off.h"

#include <algorithm>
#include <cmath>
#include <utility>

namespace mdlforge_vphysics
{

CPhysCollide_Impl::~CPhysCollide_Impl()
{
	for ( CPhysConvex_Impl *c : convexes )
		delete c;
}

void CPhysCollide_Impl::RecomputeUnionAABB()
{
	if ( convexes.empty() )
	{
		aabbMin.Init();
		aabbMax.Init();
		return;
	}
	aabbMin = convexes[0]->aabbMin;
	aabbMax = convexes[0]->aabbMax;
	for ( size_t i = 1; i < convexes.size(); ++i )
	{
		const Vector &mn = convexes[i]->aabbMin;
		const Vector &mx = convexes[i]->aabbMax;
		aabbMin.x = std::min( aabbMin.x, mn.x );
		aabbMin.y = std::min( aabbMin.y, mn.y );
		aabbMin.z = std::min( aabbMin.z, mn.z );
		aabbMax.x = std::max( aabbMax.x, mx.x );
		aabbMax.y = std::max( aabbMax.y, mx.y );
		aabbMax.z = std::max( aabbMax.z, mx.z );
	}
}

void CPhysCollide_Impl::RecomputeMassCenter()
{
	// Volume-weighted centroid across all convexes. Each convex has its true
	// centroid pre-computed via tetrahedral decomposition in
	// CPhysConvex_Impl::RecomputeDerived. Using the AABB center here instead
	// would drift on asymmetric hulls and cause the engine to seat the rigid
	// body at a visibly wrong offset from its bone. Calls to
	// CollideSetMassCenter still override this when $masscenter is set in QC.
	float totalVol = 0.0f;
	Vector accum( 0.0f, 0.0f, 0.0f );
	for ( const CPhysConvex_Impl *c : convexes )
	{
		accum   += c->centroid * c->volume;
		totalVol += c->volume;
	}
	if ( totalVol > 0.0f )
		massCenter = accum / totalVol;
	else
		massCenter = 0.5f * ( aabbMin + aabbMax );
}

Vector CPhysCollide_Impl::ComputeRotationInertia() const
{
	// Mean squared distance from the mass center along each axis. A convex
	// adds its own spread plus the squared distance of its centroid.
	double spread[3] = { 0.0, 0.0, 0.0 };
	double totalVol = 0.0;
	for ( const CPhysConvex_Impl *c : convexes )
	{
		const double ixx = c->inertiaDiag.x, iyy = c->inertiaDiag.y, izz = c->inertiaDiag.z;
		const double own[3] = { 0.5 * ( iyy + izz - ixx ), 0.5 * ( ixx + izz - iyy ), 0.5 * ( ixx + iyy - izz ) };
		for ( int axis = 0; axis < 3; ++axis )
		{
			const double d = c->centroid[axis] - massCenter[axis];
			spread[axis] += ( std::max( own[axis], 0.0 ) + d * d ) * c->volume;
		}
		totalVol += c->volume;
	}
	if ( totalVol <= 1e-6 )
		return Vector( 0.0f, 0.0f, 0.0f );
	for ( double &s : spread )
		s /= totalVol;

	// A textbook moment of inertia is the sum of the two other spreads.
	// Valve's compiler stores the root of their squared sum instead, which was
	// found by comparing its .phy files, and games are tuned for that.
	return Vector(
		static_cast<float>( std::hypot( spread[1], spread[2] ) ),
		static_cast<float>( std::hypot( spread[0], spread[2] ) ),
		static_cast<float>( std::hypot( spread[0], spread[1] ) ) );
}

Vector CPhysCollide_Impl::ComputeOrthographicAreas() const
{
	constexpr int kLines = 512;
	Vector areas( 1.0f, 1.0f, 1.0f );
	std::vector< std::pair<float, float> > spans;
	for ( int axis = 0; axis < 3; ++axis )
	{
		const int u = ( axis + 1 ) % 3;
		const int v = ( axis + 2 ) % 3;
		const float width  = aabbMax[u] - aabbMin[u];
		const float height = aabbMax[v] - aabbMin[v];
		if ( width <= 0.0f || height <= 0.0f )
			continue;

		// Add up what the convexes cover on evenly spaced lines.
		double covered = 0.0;
		for ( int line = 0; line < kLines; ++line )
		{
			const float at = aabbMin[v] + height * ( line + 0.5f ) / kLines;
			spans.clear();
			for ( const CPhysConvex_Impl *c : convexes )
			{
				if ( at < c->aabbMin[v] || at > c->aabbMax[v] )
					continue;
				// The shadow of a convex on the line reaches from the lowest to
				// the highest point where one of its edges crosses it.
				float lo = aabbMax[u], hi = aabbMin[u];
				for ( size_t i = 0; i + 2 < c->triangles.size(); i += 3 )
				{
					for ( int e = 0; e < 3; ++e )
					{
						const Vector &a = c->points[ c->triangles[ i + e ] ];
						const Vector &b = c->points[ c->triangles[ i + ( e + 1 ) % 3 ] ];
						if ( ( a[v] <= at ) == ( b[v] <= at ) )
							continue;
						const float x = a[u] + ( b[u] - a[u] ) * ( at - a[v] ) / ( b[v] - a[v] );
						lo = std::min( lo, x );
						hi = std::max( hi, x );
					}
				}
				if ( hi > lo )
					spans.emplace_back( lo, hi );
			}

			// Overlapping convexes only count once.
			std::sort( spans.begin(), spans.end() );
			float end = aabbMin[u];
			for ( const auto &span : spans )
			{
				covered += std::max( 0.0f, span.second - std::max( span.first, end ) );
				end = std::max( end, span.second );
			}
		}
		areas[axis] = static_cast<float>( std::min( 1.0, covered / ( static_cast<double>( width ) * kLines ) ) );
	}
	return areas;
}

CPhysCollide_Impl *CPhysCollide_Impl::Build( CPhysConvex_Impl **convex, int count )
{
	if ( convex == nullptr || count <= 0 )
		return nullptr;

	auto *out = new CPhysCollide_Impl();
	out->convexes.reserve( count );
	for ( int i = 0; i < count; ++i )
	{
		if ( convex[i] != nullptr )
			out->convexes.push_back( convex[i] );
	}
	if ( out->convexes.empty() )
	{
		delete out;
		return nullptr;
	}
	out->RecomputeUnionAABB();
	out->RecomputeMassCenter();
	return out;
}

} // namespace mdlforge_vphysics
